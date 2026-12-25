using System;
using System.Collections.Generic;
using System.Linq;
using Orion.Web.Jobs;

namespace Orion.Web.Reports
{
    internal static class QuickJobLaborCost
    {
        internal static QuickJobCosting Calculate(
            CoreJobDto job,
            QuickJobTimeReportDTO report,
            IEnumerable<(int WorkYear, QuickJobEmployees Employee)> yearlyHours,
            IReadOnlyDictionary<(int ScheduleId, int EmployeeId), decimal> rates)
        {
            var costing = new QuickJobCosting
            {
                Multiplier = job.LaborMultiplier,
                ContingencyPercent = job.ContingencyPercent,
                TotalBudget = job.TotalBudget
            };

            if (!job.HourlyRateScheduleId.HasValue || !job.LaborMultiplier.HasValue)
            {
                costing.Issue = "Assign an hourly rate schedule and multiplier on Edit Job.";
                return costing;
            }

            var missingRates = new SortedSet<string>();
            decimal rawLabor = 0;
            foreach (var yearGroup in yearlyHours.Where(x => x.Employee.Regular != 0 || x.Employee.Overtime != 0).GroupBy(x => x.WorkYear))
            {
                var scheduleId = job.RateScheduleForYear(yearGroup.Key).Value;
                foreach (var (_, employee) in yearGroup)
                {
                    if (!rates.TryGetValue((scheduleId, employee.EmployeeId), out var rate))
                    {
                        missingRates.Add($"{employee.EmployeeName} (ID {employee.EmployeeId}, {yearGroup.Key})");
                        continue;
                    }

                    rawLabor += (employee.Regular + (employee.Overtime * (employee.IsExempt ? 1m : 1.5m))) * rate * job.LaborMultiplier.Value;
                }
            }

            if (missingRates.Count > 0)
            {
                costing.Issue = $"Missing hourly rates for {string.Join("; ", missingRates)}.";
                return costing;
            }

            costing.Labor = decimal.Round(rawLabor, 2, MidpointRounding.AwayFromZero);
            costing.GrandTotal = costing.Labor + report.Expenses.Values.Sum();
            return costing;
        }
    }
}
