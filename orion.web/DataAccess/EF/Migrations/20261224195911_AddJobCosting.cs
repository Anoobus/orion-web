using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orion.Web.DataAccess.EF.Migrations
{
    public partial class AddJobCosting : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ContingencyPercent",
                table: "Jobs",
                type: "decimal(7,4)",
                precision: 7,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HourlyRateScheduleId",
                table: "Jobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LaborMultiplier",
                table: "Jobs",
                type: "decimal(8,4)",
                precision: 8,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalBudget",
                table: "Jobs",
                type: "decimal(16,2)",
                precision: 16,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "HourlyRateSchedules",
                columns: table => new
                {
                    HourlyRateScheduleId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HourlyRateSchedules", x => x.HourlyRateScheduleId);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeHourlyRates",
                columns: table => new
                {
                    EmployeeHourlyRateId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HourlyRateScheduleId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeHourlyRates", x => x.EmployeeHourlyRateId);
                    table.ForeignKey(
                        name: "FK_EmployeeHourlyRates_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeHourlyRates_HourlyRateSchedules_HourlyRateScheduleId",
                        column: x => x.HourlyRateScheduleId,
                        principalTable: "HourlyRateSchedules",
                        principalColumn: "HourlyRateScheduleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_HourlyRateScheduleId",
                table: "Jobs",
                column: "HourlyRateScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeHourlyRates_EmployeeId",
                table: "EmployeeHourlyRates",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeHourlyRates_HourlyRateScheduleId_EmployeeId",
                table: "EmployeeHourlyRates",
                columns: new[] { "HourlyRateScheduleId", "EmployeeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HourlyRateSchedules_Year_Kind_Version",
                table: "HourlyRateSchedules",
                columns: new[] { "Year", "Kind", "Version" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Jobs_HourlyRateSchedules_HourlyRateScheduleId",
                table: "Jobs",
                column: "HourlyRateScheduleId",
                principalTable: "HourlyRateSchedules",
                principalColumn: "HourlyRateScheduleId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Jobs_HourlyRateSchedules_HourlyRateScheduleId",
                table: "Jobs");

            migrationBuilder.DropTable(
                name: "EmployeeHourlyRates");

            migrationBuilder.DropTable(
                name: "HourlyRateSchedules");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_HourlyRateScheduleId",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ContingencyPercent",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "HourlyRateScheduleId",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "LaborMultiplier",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "TotalBudget",
                table: "Jobs");
        }
    }
}
