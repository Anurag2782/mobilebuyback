using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MobileBuyback.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffOtpPayeeFollowUps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RequireOtp",
                table: "SiteSettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ShowWhenOptionId",
                table: "ConditionQuestions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstInspectedAt",
                table: "BuybackRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayeeAccount",
                table: "BuybackRequests",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayeeIfsc",
                table: "BuybackRequests",
                type: "character varying(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayeeMethod",
                table: "BuybackRequests",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayeeName",
                table: "BuybackRequests",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayeeUpiId",
                table: "BuybackRequests",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhotoFile",
                table: "AdminUsers",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StaffCode",
                table: "AdminUsers",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OtpChallenges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuybackRequestId = table.Column<int>(type: "integer", nullable: false),
                    Purpose = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    VerifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    SentByAdminId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OtpChallenges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OtpChallenges_BuybackRequests_BuybackRequestId",
                        column: x => x.BuybackRequestId,
                        principalTable: "BuybackRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OtpChallenges_BuybackRequestId_Purpose",
                table: "OtpChallenges",
                columns: new[] { "BuybackRequestId", "Purpose" });

            // Requests already inspected keep the customer's number hidden from agents.
            migrationBuilder.Sql("UPDATE \"BuybackRequests\" SET \"FirstInspectedAt\" = \"InspectionCompletedAt\" WHERE \"InspectionCompletedAt\" IS NOT NULL;");
            // "shop" becomes "store" in wording already saved in the database.
            foreach (var (table, column) in new[] { ("PricingSettings", "Disclaimer"), ("PricingRules", "CustomerMessage"), ("ConditionQuestions", "HelpText") })
                migrationBuilder.Sql($"UPDATE \"{table}\" SET \"{column}\" = replace(replace(\"{column}\", 'The shop', 'The store'), 'the shop', 'the store') WHERE \"{column}\" ILIKE '%the shop%';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OtpChallenges");

            migrationBuilder.DropColumn(
                name: "RequireOtp",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "ShowWhenOptionId",
                table: "ConditionQuestions");

            migrationBuilder.DropColumn(
                name: "FirstInspectedAt",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "PayeeAccount",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "PayeeIfsc",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "PayeeMethod",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "PayeeName",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "PayeeUpiId",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "PhotoFile",
                table: "AdminUsers");

            migrationBuilder.DropColumn(
                name: "StaffCode",
                table: "AdminUsers");
        }
    }
}
