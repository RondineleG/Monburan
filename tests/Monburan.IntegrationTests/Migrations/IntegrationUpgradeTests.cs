using FluentAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Monburan.IntegrationTests.Infrastructure;

using Npgsql;
using Xunit;

namespace Monburan.IntegrationTests.Migrations;

public sealed class IntegrationUpgradeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Upgrade_PreservesHistoryAndRequiresReconnectionOnlyWithoutCandidate(bool legacy)
    {
        var database = new PostgresDatabase();
        await database.InitializeAsync();
        try
        {
            await using var db = database.CreateContext();
            var migrator = db.GetService<IMigrator>();
            if (legacy)
            {
                await migrator.MigrateAsync("CarreiraInternacionalDaVaga");
                // Estrutura efetivamente emitida no #122 antes da convergência.
                await db.Database.ExecuteSqlRawAsync("""
                    ALTER TABLE "CareerProfiles" ADD COLUMN "PreferredCountries" text;
                    ALTER TABLE "SubscriptionPlans" ADD COLUMN "HasInternationalJobs" boolean NOT NULL DEFAULT false;
                    CREATE TABLE "IntegrationTokens" (
                        "Id" uuid CONSTRAINT "PK_IntegrationTokens" PRIMARY KEY, "UserId" uuid NOT NULL,
                        "Name" varchar(120) NOT NULL, "Prefix" varchar(16) NOT NULL, "TokenHash" varchar(64) NOT NULL,
                        "Scopes" varchar(500) NOT NULL, "ExpiresAt" timestamptz NOT NULL, "RevokedAt" timestamptz,
                        "LastUsedAt" timestamptz, "CreatedAt" timestamptz NOT NULL, "CreatedBy" varchar(100) NOT NULL,
                        "DeletedAt" timestamptz, "DeletedBy" varchar(100) NOT NULL, "IsDeleted" boolean NOT NULL DEFAULT false,
                        "TenantId" varchar(50) NOT NULL, "UpdatedAt" timestamptz, "UpdatedBy" varchar(100) NOT NULL, "RequestId" uuid);
                    CREATE UNIQUE INDEX "IX_IntegrationTokens_TenantId_Id" ON "IntegrationTokens" ("TenantId","Id");
                    CREATE UNIQUE INDEX "IX_IntegrationTokens_TokenHash" ON "IntegrationTokens" ("TokenHash");
                    CREATE UNIQUE INDEX "IX_IntegrationTokens_RequestId" ON "IntegrationTokens" ("RequestId");
                    INSERT INTO "IntegrationTokens" ("Id","UserId","Name","Prefix","TokenHash","Scopes","ExpiresAt",
                         "CreatedAt","CreatedBy","DeletedBy","UpdatedBy","TenantId","RequestId")
                    VALUES (gen_random_uuid(),gen_random_uuid(),'Legacy','mbi_test',repeat('a',64),'readiness:read,jobs:read',
                         now()+interval '1 day',now(),'test','','','default',gen_random_uuid());
                    """);
            }
            else
            {
                // A dev chegou a 29/11 sem passar pelas migrations da branch de 12 a 25/11.
                await migrator.MigrateAsync("FeatureFlagsEGruposDeAcesso");
                var script = migrator.GenerateScript("PrepararIntegracaoLegada", "DireitoVagasInternacionais");
                await db.Database.ExecuteSqlRawAsync(script);
                await db.Database.ExecuteSqlRawAsync("""
                    INSERT INTO "IntegrationTokens" ("Id","UserId","CandidateId","Name","TokenHash","Scopes","ExpiresAt",
                         "CreatedAt","CreatedBy","DeletedBy","UpdatedBy","TenantId")
                    VALUES (gen_random_uuid(),gen_random_uuid(),gen_random_uuid(),'Dev',repeat('a',64),'readiness:read jobs:read',
                         now()+interval '1 day',now(),'test','','','default');
                    """);
            }

            // A reconciliação não admite Down destrutivo. Exercitar o rollback suportado
            // com cópia física da dev, dentro do PostgreSQL exclusivo deste teste.
            var source = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
            if (!legacy)
            {
                NpgsqlConnection.ClearPool((NpgsqlConnection)db.Database.GetDbConnection());
                await using var admin = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(source.ConnectionString)
                    { Database = "postgres", Pooling = false }.ConnectionString);
                await admin.OpenAsync();
                var template = new NpgsqlCommandBuilder().QuoteIdentifier(source.Database!);
                await using var backup = new NpgsqlCommand($"CREATE DATABASE dev_backup TEMPLATE {template}", admin);
                await backup.ExecuteNonQueryAsync();
            }

            await db.Database.MigrateAsync();
            await db.Database.MigrateAsync();
            (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
            var token = await db.IntegrationTokens.AsNoTracking().SingleAsync();
            token.TokenHash.Should().Be(new string('a', 64));
            token.ScopeList.Should().Equal("readiness:read", "jobs:read");
            token.IsActive.Should().Be(!legacy);
            if (legacy)
            {
                token.RevokedAt.Should().NotBeNull();
                token.RequestId.Should().NotBeNull();
                token.Prefix.Should().Be("mbi_test");
            }
            else
            {
                token.CandidateId.Should().NotBeEmpty();
                token.RevokedAt.Should().BeNull();

                await using var admin = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(source.ConnectionString)
                    { Database = "postgres", Pooling = false }.ConnectionString);
                await admin.OpenAsync();
                await using var restore = new NpgsqlCommand("CREATE DATABASE dev_restored TEMPLATE dev_backup", admin);
                await restore.ExecuteNonQueryAsync();
                source.Database = "dev_restored";
                await using var restored = new NpgsqlConnection(source.ConnectionString);
                await restored.OpenAsync();
                await using var check = new NpgsqlCommand("""
                    SELECT count(*) FROM "IntegrationTokens"
                    WHERE "CandidateId" = @candidate AND "TokenHash" = @hash AND "RevokedAt" IS NULL
                      AND "Scopes" = 'readiness:read jobs:read'
                    """, restored);
                check.Parameters.AddWithValue("candidate", token.CandidateId);
                check.Parameters.AddWithValue("hash", token.TokenHash);
                (await check.ExecuteScalarAsync()).Should().Be(1L);
            }
        }
        finally
        {
            await database.DisposeAsync();
        }
    }
}
