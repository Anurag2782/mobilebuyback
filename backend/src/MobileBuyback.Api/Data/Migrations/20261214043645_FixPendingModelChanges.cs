using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MobileBuyback.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class FixPendingModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AgentCanBuy",
                table: "InspectionSettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "AgentMaxOffer",
                table: "InspectionSettings",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AgentCanBuy",
                table: "InspectionSettings");

            migrationBuilder.DropColumn(
                name: "AgentMaxOffer",
                table: "InspectionSettings");
        }
    }
}
