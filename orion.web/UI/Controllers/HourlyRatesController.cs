using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Orion.Web.Common;
using Orion.Web.DataAccess.EF;
using Orion.Web.Employees;
using Orion.Web.Reports;

namespace Orion.Web.UI.Controllers
{
    [Authorize(Roles = UserRoleName.Admin)]
    [AutoValidateAntiforgeryToken]
    public class HourlyRatesController : Controller
    {
        private const int FirstRateYear = 2020;

        private readonly OrionDbContext db;
        private readonly bool canSeed;

        public HourlyRatesController(OrionDbContext db, IWebHostEnvironment environment, IConfiguration configuration)
        {
            this.db = db;
            var seedDatabase = configuration["HourlyRates:DevelopmentSeedDatabase"];
            if (environment.IsDevelopment() && !string.IsNullOrWhiteSpace(seedDatabase))
            {
                var connection = new SqlConnectionStringBuilder(configuration.GetConnectionString(OrionDbContext.CONNSTRINGNAME));
                var host = connection.DataSource.Split(',', '\\')[0].Replace("tcp:", "", StringComparison.OrdinalIgnoreCase);
                canSeed = host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host is "127.0.0.1" or "." or "(local)" or "(localdb)";
                canSeed &= string.Equals(connection.InitialCatalog, seedDatabase, StringComparison.OrdinalIgnoreCase);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? year, bool skipCopy = false)
        {
            var currentYear = DateTimeWithZone.EasternStandardTime.Year;
            var years = Enumerable.Range(FirstRateYear, currentYear + 3 - FirstRateYear).Reverse().ToArray();
            var selectedYear = year.HasValue && years.Contains(year.Value) ? year.Value : currentYear;
            var selectedAndPrevious = await db.HourlyRateSchedules.LatestByYearAndKind()
                .Where(x => x.Year == selectedYear || x.Year == selectedYear - 1)
                .AsNoTracking().Include(x => x.Rates).OrderBy(x => x.Kind).ToArrayAsync();
            var columns = selectedAndPrevious.Where(x => x.Year == selectedYear).ToArray();
            if (columns.Length == 0)
                columns = NewSchedules(selectedYear);

            var sourceYears = Array.Empty<int>();
            if (!await YearHasRates(selectedYear))
            {
                var employeesWithRates = db.HourlyRateEmployees();
                sourceYears = await db.HourlyRateSchedules.LatestByYearAndKind()
                    .Where(x => x.Year != selectedYear && x.Rates.Any(rate =>
                        employeesWithRates.Any(employee => employee.EmployeeId == rate.EmployeeId)))
                    .Select(x => x.Year).Distinct().OrderByDescending(x => x).ToArrayAsync();
            }

            var employees = await db.HourlyRateEmployees().AsNoTracking()
                .OrderBy(x => x.Last).ThenBy(x => x.First).ThenBy(x => x.EmployeeId).ToArrayAsync();
            var disabledEmployees = await db.Employees.AsNoTracking()
                .Where(x => x.UserRole.Name == UserRoleName.Disabled)
                .OrderBy(x => x.Last).ThenBy(x => x.First).ThenBy(x => x.EmployeeId).ToArrayAsync();
            var previousRates = selectedAndPrevious.Where(x => x.Year == selectedYear - 1)
                .SelectMany(x => x.Rates.Select(rate => (Key: (x.Kind, rate.EmployeeId), rate.Rate)))
                .ToDictionary(x => x.Key, x => x.Rate);
            var historyYears = await HistoryYearOptions();
            return View(new HourlyRatesViewModel(selectedYear, years, employees, columns, previousRates, sourceYears, !skipCopy, canSeed, historyYears, disabledEmployees));
        }

        [HttpPost]
        public async Task<IActionResult> HistoryReport(int startYear, int endYear)
        {
            var historyYears = await HistoryYearOptions();
            if (historyYears.Length == 0)
                return BackToYear(DateTimeWithZone.EasternStandardTime.Year, "No hourly rates are saved yet.");
            if (startYear < historyYears[0] || endYear > historyYears[^1] || startYear > endYear)
                return BackToYear(historyYears[0], "Choose a starting year and ending year from the saved rate history.");

            var years = Enumerable.Range(startYear, endYear - startYear + 1).ToArray();
            var schedules = await db.HourlyRateSchedules.LatestByYearAndKind()
                .Where(x => x.Year >= startYear && x.Year <= endYear)
                .AsNoTracking().Include(x => x.Rates).ToArrayAsync();
            var rates = schedules.SelectMany(schedule => schedule.Rates.Select(rate =>
                    (Key: (schedule.Year, schedule.Kind, rate.EmployeeId), rate.Rate)))
                .ToDictionary(x => x.Key, x => x.Rate);

            var activeEmployees = await db.HourlyRateEmployees().AsNoTracking().ToArrayAsync();
            var activeIds = activeEmployees.Select(x => x.EmployeeId).ToHashSet();
            var historicalIds = rates.Keys.Select(x => x.EmployeeId).Where(id => !activeIds.Contains(id)).Distinct().ToArray();
            var historicalEmployees = historicalIds.Length == 0
                ? Array.Empty<Employee>()
                : await db.Employees.AsNoTracking()
                    .Where(x => historicalIds.Contains(x.EmployeeId) && x.UserName != "admin@company.com")
                    .ToArrayAsync();
            var employees = activeEmployees.Concat(historicalEmployees)
                .OrderBy(x => x.Last).ThenBy(x => x.First).ThenBy(x => x.EmployeeId).ToArray();
            var rows = employees.Select(employee => new HourlyRateHistoryRow(
                $"{employee.First} {employee.Last}".Trim(),
                years.SelectMany(year => new[] { HourlyRateKind.Normal, HourlyRateKind.SomIsid }
                    .Select(kind => rates.TryGetValue((year, kind, employee.EmployeeId), out var rate) ? (decimal?)rate : null))
                    .ToArray())).ToArray();

            var stream = HourlyRateHistoryExcelExport.AsXls(startYear, endYear, rows);
            return File(stream, HourlyRateHistoryExcelExport.ContentType, $"HourlyRateHistory-{startYear}-{endYear}.xlsx");
        }

        [HttpPost]
        public async Task<IActionResult> SelectYear(int year)
        {
            if (!ModelState.IsValid || !IsSelectableYear(year))
                return RedirectToAction(nameof(Index));

            if (await db.HourlyRateSchedules.AnyAsync(x => x.Year == year))
                return BackToYear(year);

            db.HourlyRateSchedules.AddRange(NewSchedules(year));
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (IsSqlError(ex, 2601, 2627))
            {
                // A concurrent request already created the schedules for this year.
            }

            return BackToYear(year);
        }

        [HttpPost]
        public async Task<IActionResult> CopyPreview(int year, int sourceYear, decimal? adjustment)
        {
            if (!ModelState.IsValid || !IsSelectableYear(year) || year == sourceYear ||
                !adjustment.HasValue || adjustment.Value < -100)
            {
                return BadRequest(new { message = "Choose a source year and enter an adjustment of −100% or higher." });
            }

            if (await YearHasRates(year))
                return Conflict(new { message = "Rates already exist for this year. Reload the page before editing." });

            var employees = db.HourlyRateEmployees();
            var rates = await db.HourlyRateSchedules.LatestByYearAndKind()
                .Where(x => x.Year == sourceYear).SelectMany(x => x.Rates
                    .Where(rate => employees.Any(employee => employee.EmployeeId == rate.EmployeeId))
                    .Select(rate => new { x.Kind, rate.EmployeeId, rate.Rate })).ToArrayAsync();
            if (rates.Length == 0)
                return BadRequest(new { message = "That year has no rates for active employees." });

            var factor = 1 + (adjustment.Value / 100);
            if (rates.Any(x => x.Rate > 0 && factor > 100000000m / x.Rate))
                return BadRequest(new { message = "The adjustment would put a rate outside the allowed range." });

            var adjusted = rates.Select(x => new
            {
                x.Kind,
                x.EmployeeId,
                Rate = decimal.Round(x.Rate * factor, 4, MidpointRounding.AwayFromZero)
            }).ToArray();
            if (adjusted.Any(x => !IsValidRate(x.Rate)))
                return BadRequest(new { message = "The adjustment would put a rate outside the allowed range." });

            return Json(adjusted.Select(x => new
            {
                Kind = (int)x.Kind,
                x.EmployeeId,
                Rate = x.Rate.ToString("0.####", CultureInfo.InvariantCulture)
            }));
        }

        [HttpPost]
        [RequestFormLimits(ValueCountLimit = 4096)]
        public async Task<IActionResult> Save([FromForm] SaveHourlyRatesRequest request, bool preview)
        {
            var year = request.Year;
            var wantsJson = preview || Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);
            IActionResult Invalid(string message) => wantsJson ? BadRequest(new { message }) : BackToYear(year, message);

            if (!ModelState.IsValid)
                return Invalid("Enter valid nonnegative rates with up to four decimal places.");
            if (request.Seed && !canSeed)
                return Forbid();
            if (!IsSelectableYear(year))
                return Invalid("Select a year from the Hourly Rates dropdown.");

            // Keep job assignments stable between counting affected jobs and committing rate changes.
            await using var transaction = preview ? null : await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var schedules = await db.HourlyRateSchedules.Where(x => x.Year == year).Include(x => x.Rates).ToArrayAsync();
                var isNewYear = schedules.Length == 0;
                if (isNewYear)
                    schedules = NewSchedules(year);

                var current = schedules.GroupBy(x => x.Kind)
                    .ToDictionary(x => x.Key, x => x.OrderByDescending(schedule => schedule.Version).First());
                if (request.Schedules.Count != current.Count ||
                    request.Schedules.Select(x => x.Kind).Distinct().Count() != current.Count ||
                    request.Schedules.Any(x => !current.TryGetValue(x.Kind, out var schedule) ||
                        schedule.HourlyRateScheduleId != x.Id || EncodeRowVersion(schedule.RowVersion) != x.RowVersion))
                {
                    return Invalid("The rate schedules changed. Reload the page before editing.");
                }

                var employees = await db.HourlyRateEmployees().AsNoTracking().ToArrayAsync();
                var disabledIds = await db.Employees.AsNoTracking()
                    .Where(x => x.UserRole.Name == UserRoleName.Disabled)
                    .Select(x => x.EmployeeId).ToArrayAsync();
                var eligibleIds = employees.Select(x => x.EmployeeId).Concat(disabledIds).ToHashSet();
                if (request.Schedules.SelectMany(x => x.Rates).Any(x => !eligibleIds.Contains(x.Key) ||
                    (x.Value.HasValue && !IsValidRate(x.Value.Value))))
                {
                    return Invalid("Enter valid nonnegative rates with up to four decimal places.");
                }

                var updates = BuildRateUpdates(schedules, current, employees, request);
                var affectedSchedules = updates.Keys.Where(x => x.HourlyRateScheduleId != 0)
                    .Select(x => x.HourlyRateScheduleId).ToArray();
                var affectedJobs = affectedSchedules.Length == 0 ? 0 : await db.Jobs.CountAsync(x =>
                    (x.HourlyRateScheduleId.HasValue && affectedSchedules.Contains(x.HourlyRateScheduleId.Value)) ||
                    x.RateChanges.Any(change => affectedSchedules.Contains(change.HourlyRateScheduleId)));
                if (preview)
                    return Json(new { affectedJobs, hasChanges = updates.Count > 0 });

                if (updates.Count == 0)
                    return Invalid("No rate changes to save.");
                if (request.ConfirmedJobCount != affectedJobs)
                    return Invalid("The job impact needs to be confirmed. Review the count and save again.");

                foreach (var update in updates)
                {
                    ApplyRates(update.Key, update.Value);
                    if (!isNewYear)
                    {
                        // Write the parent row to advance its concurrency token when its rates change.
                        db.Entry(update.Key).Property(x => x.IsPublished).IsModified = true;
                    }
                }

                if (isNewYear)
                    db.HourlyRateSchedules.AddRange(schedules);

                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                var message = $"Rates for {year} saved.";
                if (!wantsJson)
                    return BackToYear(year, message);

                TempData["HourlyRateMessage"] = message;
                return Json(new { redirectUrl = Url.Action(nameof(Index), new { year }) });
            }
            catch (DbUpdateConcurrencyException)
            {
                return Invalid("The rate schedules changed. Reload the page before editing.");
            }
            catch (Exception ex) when (IsSqlError(ex, 1205, 2601, 2627))
            {
                return Invalid("Rates or job assignments changed during the save. Review the latest rates and try again.");
            }
        }

        private static Dictionary<HourlyRateSchedule, Dictionary<int, decimal?>> BuildRateUpdates(
            HourlyRateSchedule[] schedules,
            Dictionary<HourlyRateKind, HourlyRateSchedule> current,
            Employee[] employees,
            SaveHourlyRatesRequest request)
        {
            var updates = new Dictionary<HourlyRateSchedule, Dictionary<int, decimal?>>();
            foreach (var edit in request.Schedules)
            {
                var schedule = current[edit.Kind];
                if (request.Seed)
                {
                    var savedEmployeeIds = schedule.Rates.Select(x => x.EmployeeId).ToHashSet();
                    var supplement = edit.Kind == HourlyRateKind.SomIsid ? 10 : 0;
                    foreach (var employee in employees)
                    {
                        if ((!edit.Rates.TryGetValue(employee.EmployeeId, out var rate) || !rate.HasValue) &&
                            !savedEmployeeIds.Contains(employee.EmployeeId))
                        {
                            edit.Rates[employee.EmployeeId] = (employee.IsExempt ? 50 : 40) + supplement;
                        }
                    }
                }

                var changed = ChangedRates(schedule, edit.Rates);
                if (changed.Count == 0)
                    continue;

                updates.Add(schedule, changed);
                // Older schedules may still be assigned to jobs. Apply the same employee-level edits.
                foreach (var older in schedules.Where(x => x.Kind == edit.Kind && x != schedule))
                {
                    var olderChanges = ChangedRates(older, changed);
                    if (olderChanges.Count > 0)
                        updates.Add(older, olderChanges);
                }
            }

            return updates;
        }

        private static Dictionary<int, decimal?> ChangedRates(HourlyRateSchedule schedule, Dictionary<int, decimal?> rates)
        {
            var existing = schedule.Rates.ToDictionary(x => x.EmployeeId, x => x.Rate);
            return rates.Where(x => (existing.TryGetValue(x.Key, out var rate) ? (decimal?)rate : null) != x.Value)
                .ToDictionary(x => x.Key, x => x.Value);
        }

        private void ApplyRates(HourlyRateSchedule schedule, Dictionary<int, decimal?> changes)
        {
            var existing = schedule.Rates.ToDictionary(x => x.EmployeeId);
            foreach (var (employeeId, newRate) in changes)
            {
                existing.TryGetValue(employeeId, out var entry);
                if (newRate.HasValue)
                {
                    if (entry == null)
                        schedule.Rates.Add(new EmployeeHourlyRate { EmployeeId = employeeId, Rate = newRate.Value });
                    else
                        entry.Rate = newRate.Value;
                }
                else if (entry != null)
                {
                    schedule.Rates.Remove(entry);
                    db.EmployeeHourlyRates.Remove(entry);
                }
            }
        }

        private Task<bool> YearHasRates(int year) =>
            db.HourlyRateSchedules.AnyAsync(x => x.Year == year && x.Rates.Any());

        private async Task<int[]> HistoryYearOptions()
        {
            var ratedYears = await db.HourlyRateSchedules.Where(x => x.Rates.Any())
                .Select(x => x.Year).Distinct().OrderBy(x => x).ToArrayAsync();
            return ratedYears.Length == 0
                ? Array.Empty<int>()
                : Enumerable.Range(ratedYears[0], ratedYears[^1] - ratedYears[0] + 1).ToArray();
        }

        private static bool IsSelectableYear(int year) =>
            year >= FirstRateYear && year <= DateTimeWithZone.EasternStandardTime.Year + 2;

        private static HourlyRateSchedule[] NewSchedules(int year) => new[]
        {
            new HourlyRateSchedule { Year = year, Kind = HourlyRateKind.Normal, Version = 1 },
            new HourlyRateSchedule { Year = year, Kind = HourlyRateKind.SomIsid, Version = 1 }
        };

        private static string EncodeRowVersion(byte[] rowVersion) =>
            rowVersion == null ? null : Convert.ToBase64String(rowVersion);

        private static bool IsValidRate(decimal rate) =>
            rate >= 0 && rate <= 99999999.9999m && decimal.Round(rate, 4) == rate;

        private static bool IsSqlError(Exception ex, params int[] codes) =>
            ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException sql && codes.Contains(sql.Number);

        private IActionResult BackToYear(int year, string message = null)
        {
            if (message != null)
                TempData["HourlyRateMessage"] = message;
            return RedirectToAction(nameof(Index), new { year });
        }
    }

    public record HourlyRatesViewModel(int Year, int[] Years, Employee[] Employees, HourlyRateSchedule[] Columns,
        Dictionary<(HourlyRateKind Kind, int EmployeeId), decimal> PreviousRates, int[] SourceYears, bool OfferCopy, bool CanSeed,
        int[] HistoryYears, Employee[] DisabledEmployees);

    public class SaveHourlyRatesRequest
    {
        public int Year { get; set; }
        public List<HourlyRateScheduleEdit> Schedules { get; set; } = new List<HourlyRateScheduleEdit>();
        public bool Seed { get; set; }
        public int? ConfirmedJobCount { get; set; }
    }

    public class HourlyRateScheduleEdit
    {
        public int Id { get; set; }
        public HourlyRateKind Kind { get; set; }
        public string RowVersion { get; set; }
        public Dictionary<int, decimal?> Rates { get; set; } = new Dictionary<int, decimal?>();
    }
}
