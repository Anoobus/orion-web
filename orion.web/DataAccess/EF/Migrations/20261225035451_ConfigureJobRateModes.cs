using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orion.Web.DataAccess.EF.Migrations
{
    public partial class ConfigureJobRateModes : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_JobRateChanges_EffectiveYear",
                table: "JobRateChanges");

            migrationBuilder.AddColumn<bool>(
                name: "UseAdvancedRates",
                table: "Jobs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                @"UPDATE j
                  SET UseAdvancedRates = 1
                  FROM dbo.Jobs AS j
                  WHERE EXISTS (SELECT 1 FROM dbo.JobRateChanges AS r WHERE r.JobId = j.JobId)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_JobRateChanges_EffectiveYear",
                table: "JobRateChanges",
                sql: "[EffectiveYear] BETWEEN 1 AND 9999");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_JobRateChanges_EffectiveYear",
                table: "JobRateChanges");

            migrationBuilder.DropColumn(
                name: "UseAdvancedRates",
                table: "Jobs");

            migrationBuilder.AddCheckConstraint(
                name: "CK_JobRateChanges_EffectiveYear",
                table: "JobRateChanges",
                sql: "[EffectiveYear] BETWEEN 2021 AND 9999");
        }
    }
}
