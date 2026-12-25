using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Orion.Web.Employees;

namespace Orion.Web.DataAccess.EF
{
    public enum HourlyRateKind
    {
        Normal,
        SomIsid
    }

    [Index(nameof(Year), nameof(Kind), nameof(Version), IsUnique = true)]
    public class HourlyRateSchedule
    {
        public int HourlyRateScheduleId { get; set; }
        public int Year { get; set; }
        public HourlyRateKind Kind { get; set; }
        public int Version { get; set; }
        public bool IsPublished { get; set; }
        [Timestamp]
        public byte[] RowVersion { get; set; }
        public ICollection<EmployeeHourlyRate> Rates { get; set; } = new List<EmployeeHourlyRate>();

        public static string KindLabel(HourlyRateKind kind) => kind == HourlyRateKind.Normal ? "Normal" : "SOM ISID";

        public string Label => $"{Year}: {KindLabel(Kind)}";
    }

    internal static class HourlyRateQueries
    {
        public static IQueryable<HourlyRateSchedule> LatestByYearAndKind(this IQueryable<HourlyRateSchedule> schedules) =>
            schedules.Where(schedule => !schedules.Any(newer =>
                newer.Year == schedule.Year && newer.Kind == schedule.Kind && newer.Version > schedule.Version));

        public static IQueryable<Employee> HourlyRateEmployees(this OrionDbContext db) =>
            db.Employees.Where(employee => employee.UserRole.Name != UserRoleName.Disabled &&
                employee.UserName != "admin@company.com");
    }

    [Index(nameof(HourlyRateScheduleId), nameof(EmployeeId), IsUnique = true)]
    public class EmployeeHourlyRate
    {
        public int EmployeeHourlyRateId { get; set; }
        public int HourlyRateScheduleId { get; set; }
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; }
        [Precision(12, 4)]
        public decimal Rate { get; set; }
    }
}
