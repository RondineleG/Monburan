using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Monburan.Web.Data;

namespace Monburan.Web.Migrations;

// A versão experimental de 24/11 não chegou a dev. Separar seus dados antes das
// migrations canônicas de 26 e 29/11, sem alterar migrations já publicadas em dev.
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261125120000_PrepararIntegracaoLegada")]
public sealed class PrepararIntegracaoLegada : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $legacy$
            BEGIN
                IF EXISTS (SELECT FROM information_schema.columns
                           WHERE table_schema = current_schema() AND table_name = 'IntegrationTokens' AND column_name = 'Prefix')
                   AND NOT EXISTS (SELECT FROM information_schema.columns
                                   WHERE table_schema = current_schema() AND table_name = 'IntegrationTokens' AND column_name = 'CandidateId') THEN
                    ALTER TABLE "IntegrationTokens" RENAME TO "IntegrationTokensLegado";
                    ALTER TABLE "IntegrationTokensLegado" RENAME CONSTRAINT "PK_IntegrationTokens" TO "PK_IntegrationTokensLegado";
                    ALTER INDEX "IX_IntegrationTokens_TenantId_Id" RENAME TO "IX_IntegrationTokensLegado_TenantId_Id";
                    ALTER INDEX IF EXISTS "IX_IntegrationTokens_RequestId" RENAME TO "IX_IntegrationTokensLegado_RequestId";
                    ALTER TABLE "IntegrationTokensLegado" ADD COLUMN IF NOT EXISTS "RequestId" uuid;
                    ALTER TABLE "SubscriptionPlans" RENAME COLUMN "HasInternationalJobs" TO "HasInternationalJobsLegado";
                END IF;
            END $legacy$;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve o histórico de integração. Reverta o aplicativo ou restaure o backup anterior.");
}
