using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MobileBuyback.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAgentsInspectionBillingRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AssignedAgentId",
                table: "PickupBookings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssignedAgentName",
                table: "PickupBookings",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CollectedAt",
                table: "PickupBookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CollectedByAdminId",
                table: "PickupBookings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CollectedByName",
                table: "PickupBookings",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomerEmail",
                table: "BuybackRequests",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InspectedAmount",
                table: "BuybackRequests",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InspectionAnswersJson",
                table: "BuybackRequests",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InspectionByAdminId",
                table: "BuybackRequests",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InspectionByName",
                table: "BuybackRequests",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InspectionCompletedAt",
                table: "BuybackRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InspectionOutcome",
                table: "BuybackRequests",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InspectionRulesJson",
                table: "BuybackRequests",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InspectionStartedAt",
                table: "BuybackRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "AdminUsers",
                type: "character varying(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "AdminUsers",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Admin");

            migrationBuilder.CreateTable(
                name: "AnswerChangeLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuybackRequestId = table.Column<int>(type: "integer", nullable: false),
                    ConditionQuestionId = table.Column<int>(type: "integer", nullable: false),
                    QuestionText = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    PreviousAnswer = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    PreviousSetBy = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    PreviousSetByName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NewAnswer = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ChangedBy = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ChangedByAdminId = table.Column<int>(type: "integer", nullable: false),
                    ChangedByName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnswerChangeLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnswerChangeLogs_BuybackRequests_BuybackRequestId",
                        column: x => x.BuybackRequestId,
                        principalTable: "BuybackRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Invoices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuybackRequestId = table.Column<int>(type: "integer", nullable: false),
                    Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    FinancialYear = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    IssuedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    DataJson = table.Column<string>(type: "jsonb", nullable: false),
                    AccessTokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EmailedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EmailedTo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    EmailError = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Invoices_BuybackRequests_BuybackRequestId",
                        column: x => x.BuybackRequestId,
                        principalTable: "BuybackRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PickupAssignments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PickupBookingId = table.Column<int>(type: "integer", nullable: false),
                    AgentId = table.Column<int>(type: "integer", nullable: false),
                    AgentName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AssignedByAdminId = table.Column<int>(type: "integer", nullable: false),
                    AssignedByName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    EndedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PickupAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PickupAssignments_AdminUsers_AgentId",
                        column: x => x.AgentId,
                        principalTable: "AdminUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PickupAssignments_PickupBookings_PickupBookingId",
                        column: x => x.PickupBookingId,
                        principalTable: "PickupBookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RecoveryCodes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Mobile = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    UsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecoveryCodes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RequestAnswers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuybackRequestId = table.Column<int>(type: "integer", nullable: false),
                    ConditionQuestionId = table.Column<int>(type: "integer", nullable: false),
                    ConditionOptionId = table.Column<int>(type: "integer", nullable: false),
                    QuestionText = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    OptionLabel = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SetBy = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SetByAdminId = table.Column<int>(type: "integer", nullable: true),
                    SetByName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestAnswers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RequestAnswers_BuybackRequests_BuybackRequestId",
                        column: x => x.BuybackRequestId,
                        principalTable: "BuybackRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PickupBookings_AssignedAgentId",
                table: "PickupBookings",
                column: "AssignedAgentId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerChangeLogs_BuybackRequestId",
                table: "AnswerChangeLogs",
                column: "BuybackRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_AccessTokenHash",
                table: "Invoices",
                column: "AccessTokenHash");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_BuybackRequestId",
                table: "Invoices",
                column: "BuybackRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_FinancialYear_Sequence",
                table: "Invoices",
                columns: new[] { "FinancialYear", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_Number",
                table: "Invoices",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PickupAssignments_AgentId_Status",
                table: "PickupAssignments",
                columns: new[] { "AgentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PickupAssignments_PickupBookingId",
                table: "PickupAssignments",
                column: "PickupBookingId",
                unique: true,
                filter: "\"Status\" = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_RecoveryCodes_Mobile_CreatedAt",
                table: "RecoveryCodes",
                columns: new[] { "Mobile", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RequestAnswers_BuybackRequestId_ConditionQuestionId_Conditi~",
                table: "RequestAnswers",
                columns: new[] { "BuybackRequestId", "ConditionQuestionId", "ConditionOptionId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnswerChangeLogs");

            migrationBuilder.DropTable(
                name: "Invoices");

            migrationBuilder.DropTable(
                name: "PickupAssignments");

            migrationBuilder.DropTable(
                name: "RecoveryCodes");

            migrationBuilder.DropTable(
                name: "RequestAnswers");

            migrationBuilder.DropIndex(
                name: "IX_PickupBookings_AssignedAgentId",
                table: "PickupBookings");

            migrationBuilder.DropColumn(
                name: "AssignedAgentId",
                table: "PickupBookings");

            migrationBuilder.DropColumn(
                name: "AssignedAgentName",
                table: "PickupBookings");

            migrationBuilder.DropColumn(
                name: "CollectedAt",
                table: "PickupBookings");

            migrationBuilder.DropColumn(
                name: "CollectedByAdminId",
                table: "PickupBookings");

            migrationBuilder.DropColumn(
                name: "CollectedByName",
                table: "PickupBookings");

            migrationBuilder.DropColumn(
                name: "CustomerEmail",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "InspectedAmount",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "InspectionAnswersJson",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "InspectionByAdminId",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "InspectionByName",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "InspectionCompletedAt",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "InspectionOutcome",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "InspectionRulesJson",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "InspectionStartedAt",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "AdminUsers");

            migrationBuilder.DropColumn(
                name: "Role",
                table: "AdminUsers");
        }
    }
}
