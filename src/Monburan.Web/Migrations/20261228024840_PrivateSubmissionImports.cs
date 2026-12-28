using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Monburan.Web.Migrations
{
    /// <inheritdoc />
    public partial class PrivateSubmissionImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SubmissionImports",
                columns: table => new
                {
                    SubmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ImportKey = table.Column<string>(type: "text", nullable: false),
                    RequestHash = table.Column<string>(type: "text", nullable: false),
                    SourceRef = table.Column<string>(type: "text", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    PreparedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Preparation = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionImports", x => x.SubmissionId);
                    table.ForeignKey(
                        name: "FK_SubmissionImports_JobSubmissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "JobSubmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SubmissionUploads",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Digest = table.Column<string>(type: "text", nullable: false),
                    ContentType = table.Column<string>(type: "text", nullable: false),
                    StorageKey = table.Column<string>(type: "text", nullable: false),
                    Size = table.Column<int>(type: "integer", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ConsumedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionUploads", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SubmissionReviews",
                columns: table => new
                {
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewKey = table.Column<string>(type: "text", nullable: false),
                    RequestHash = table.Column<string>(type: "text", nullable: false),
                    SubmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Decision = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionReviews", x => new { x.ActorId, x.ReviewKey });
                    table.ForeignKey(
                        name: "FK_SubmissionReviews_SubmissionImports_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "SubmissionImports",
                        principalColumn: "SubmissionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionImports_OwnerId_ImportKey",
                table: "SubmissionImports",
                columns: new[] { "OwnerId", "ImportKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionReviews_SubmissionId",
                table: "SubmissionReviews",
                column: "SubmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionUploads_ExpiresAt",
                table: "SubmissionUploads",
                column: "ExpiresAt",
                filter: "\"ConsumedBy\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionUploads_OwnerId_Digest",
                table: "SubmissionUploads",
                columns: new[] { "OwnerId", "Digest" },
                unique: true,
                filter: "\"ConsumedBy\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubmissionReviews");

            migrationBuilder.DropTable(
                name: "SubmissionUploads");

            migrationBuilder.DropTable(
                name: "SubmissionImports");
        }
    }
}
