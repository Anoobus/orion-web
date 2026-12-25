using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orion.Web.DataAccess.EF.Migrations
{
    public partial class AddJobRateTimeline : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RateTimelineRevision",
                table: "Jobs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "JobRateChanges",
                columns: table => new
                {
                    JobId = table.Column<int>(type: "int", nullable: false),
                    EffectiveYear = table.Column<int>(type: "int", nullable: false),
                    HourlyRateScheduleId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobRateChanges", x => new { x.JobId, x.EffectiveYear });
                    table.CheckConstraint("CK_JobRateChanges_EffectiveYear", "[EffectiveYear] BETWEEN 2021 AND 9999");
                    table.ForeignKey(
                        name: "FK_JobRateChanges_HourlyRateSchedules_HourlyRateScheduleId",
                        column: x => x.HourlyRateScheduleId,
                        principalTable: "HourlyRateSchedules",
                        principalColumn: "HourlyRateScheduleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobRateChanges_Jobs_JobId",
                        column: x => x.JobId,
                        principalTable: "Jobs",
                        principalColumn: "JobId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JobRateChanges_HourlyRateScheduleId",
                table: "JobRateChanges",
                column: "HourlyRateScheduleId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JobRateChanges");

            migrationBuilder.DropColumn(
                name: "RateTimelineRevision",
                table: "Jobs");
        }
    }
}
