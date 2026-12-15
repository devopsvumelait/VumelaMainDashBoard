
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DashboardApp.Migrations
{
    /// <inheritdoc />
    public partial class RemoveReportUrlFromSystems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ReportUrl has already been removed from SQL Server.
            // No further operation is required.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReportUrl",
                table: "Systems",
                type: "nvarchar(max)",
                nullable: true);
        }
    }
}
