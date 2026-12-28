using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Monburan.Web.Migrations
{
    /// <inheritdoc />
    public partial class ReconciliacaoIntegrationTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Scopes",
                table: "IntegrationTokens",
                type: "character varying(500)",
                unicode: false,
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldUnicode: false,
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "IntegrationTokens",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(80)",
                oldMaxLength: 80);

            migrationBuilder.AddColumn<string>(
                name: "Prefix",
                table: "IntegrationTokens",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "RequestId",
                table: "IntegrationTokens",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationTokens_RequestId",
                table: "IntegrationTokens",
                column: "RequestId",
                unique: true);

            migrationBuilder.Sql("""
                ALTER TABLE "CareerProfiles" ADD COLUMN IF NOT EXISTS "PreferredCountries" text;

                DO $legacy$
                BEGIN
                    IF to_regclass('"IntegrationTokensLegado"') IS NOT NULL THEN
                        -- Sem vínculo histórico com o candidato, não inferir titularidade pelo e-mail atual.
                        INSERT INTO "IntegrationTokens" (
                            "Id", "UserId", "CandidateId", "Name", "TokenHash", "Scopes", "Prefix", "RequestId",
                            "ExpiresAt", "RevokedAt", "LastUsedAt", "CreatedAt", "CreatedBy", "DeletedAt",
                            "DeletedBy", "IsDeleted", "TenantId", "UpdatedAt", "UpdatedBy")
                        SELECT "Id", "UserId", '00000000-0000-0000-0000-000000000000', "Name", "TokenHash",
                            "Scopes", "Prefix", "RequestId", "ExpiresAt", COALESCE("RevokedAt", CURRENT_TIMESTAMP),
                            "LastUsedAt", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "IsDeleted", "TenantId",
                            "UpdatedAt", "UpdatedBy"
                        FROM "IntegrationTokensLegado";

                        UPDATE "SubscriptionPlans" SET "HasInternationalJobs" = "HasInternationalJobsLegado";
                        ALTER TABLE "SubscriptionPlans" DROP COLUMN "HasInternationalJobsLegado";
                        DROP TABLE "IntegrationTokensLegado";
                    END IF;
                END $legacy$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("Preserve os vínculos e a deduplicação. Reverta o aplicativo ou restaure o backup anterior.");
    }
}
