using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CountrySubmissions.Api.Migrations
{
    /// <inheritdoc />
    public partial class RestrictHistoryDeletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AuditEvents_Submissions_SubmissionId",
                table: "AuditEvents");

            migrationBuilder.DropForeignKey(
                name: "FK_Snapshots_Submissions_SubmissionId",
                table: "Snapshots");

            migrationBuilder.AddForeignKey(
                name: "FK_AuditEvents_Submissions_SubmissionId",
                table: "AuditEvents",
                column: "SubmissionId",
                principalTable: "Submissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Snapshots_Submissions_SubmissionId",
                table: "Snapshots",
                column: "SubmissionId",
                principalTable: "Submissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AuditEvents_Submissions_SubmissionId",
                table: "AuditEvents");

            migrationBuilder.DropForeignKey(
                name: "FK_Snapshots_Submissions_SubmissionId",
                table: "Snapshots");

            migrationBuilder.AddForeignKey(
                name: "FK_AuditEvents_Submissions_SubmissionId",
                table: "AuditEvents",
                column: "SubmissionId",
                principalTable: "Submissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Snapshots_Submissions_SubmissionId",
                table: "Snapshots",
                column: "SubmissionId",
                principalTable: "Submissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
