using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MobileBuyback.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SyncPendingModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdNumber",
                table: "BuybackRequests",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "IdRecordedAt",
                table: "BuybackRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IdRecordedByAdminId",
                table: "BuybackRequests",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdRecordedByName",
                table: "BuybackRequests",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdType",
                table: "BuybackRequests",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InspectionPhotos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuybackRequestId = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    StoredFileName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    OriginalFileName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedBy = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    UploadedByAdminId = table.Column<int>(type: "integer", nullable: false),
                    UploadedByName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InspectionPhotos_BuybackRequests_BuybackRequestId",
                        column: x => x.BuybackRequestId,
                        principalTable: "BuybackRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InspectionSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RequirePhonePhotos = table.Column<bool>(type: "boolean", nullable: false),
                    MinPhonePhotos = table.Column<int>(type: "integer", nullable: false),
                    MaxPhonePhotos = table.Column<int>(type: "integer", nullable: false),
                    RequireIdType = table.Column<bool>(type: "boolean", nullable: false),
                    RequireIdNumber = table.Column<bool>(type: "boolean", nullable: false),
                    RequireIdPhoto = table.Column<bool>(type: "boolean", nullable: false),
                    MaxIdPhotos = table.Column<int>(type: "integer", nullable: false),
                    IdTypes = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionPhotos_BuybackRequestId_Kind",
                table: "InspectionPhotos",
                columns: new[] { "BuybackRequestId", "Kind" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InspectionPhotos");

            migrationBuilder.DropTable(
                name: "InspectionSettings");

            migrationBuilder.DropColumn(
                name: "IdNumber",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "IdRecordedAt",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "IdRecordedByAdminId",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "IdRecordedByName",
                table: "BuybackRequests");

            migrationBuilder.DropColumn(
                name: "IdType",
                table: "BuybackRequests");
        }
    }
}
