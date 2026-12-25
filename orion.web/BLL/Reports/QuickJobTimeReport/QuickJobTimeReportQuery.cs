using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Data.Common;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Orion.Web.Common;
using Orion.Web.DataAccess;
using Orion.Web.Jobs;
using Orion.Web.Reports.QuickJobTimeReport;
using Orion.Web.Util.IoC;

namespace Orion.Web.Reports
{
    public interface IQuickJobTimeReportQuery
    {
        Task<ReportDTO<QuickJobTimeReportDTO>> RunAsync(QuickJobTimeReportCriteria criteria, bool canViewCosting);
    }

    public class QuickJobTimeReportQuery : IQuickJobTimeReportQuery, IAutoRegisterAsSingleton
    {
        private readonly IConfiguration configuration;
        private readonly ISessionAdapter _sessionAdapter;
        private readonly IJobsRepository _jobsRepository;
        private readonly IContextFactory contextFactory;

        public QuickJobTimeReportQuery(IConfiguration configuration, ISessionAdapter sessionAdapter, IJobsRepository jobsRepository, IContextFactory contextFactory)
        {
            this.configuration = configuration;
            _sessionAdapter = sessionAdapter;
            _jobsRepository = jobsRepository;
            this.contextFactory = contextFactory;
        }

        public async Task<ReportDTO<QuickJobTimeReportDTO>> RunAsync(QuickJobTimeReportCriteria criteria, bool canViewCosting)
        {
            DateTime start = criteria.PeriodSettings.Start.Date;
            DateTime end = criteria.PeriodSettings.End.Date;
            var firstWeek = WeekDTO.CreateWithWeekContaining(start);
            var lastWeek = WeekDTO.CreateWithWeekContaining(end);
            int jobId = int.Parse(criteria.SelectedJobId);
            var job = await _jobsRepository.GetForJobId(jobId);
            if (job == null)
                return null;

            var showAll = canViewCosting && criteria.ShowAllEmployeesForJob;
            int? limitToEmployeeId = showAll ? null : await _sessionAdapter.EmployeeIdAsync();

            using (var conn = new SqlConnection(configuration.GetConnectionString("SiteConnection")))
            using (var cmd = conn.CreateCommand())
            {
                conn.Open();

                cmd.CommandText = @"

Select " +

 $"	min(Convert(varchar(10),Isnull(te.Date,@WeekStart), 101)) as  {nameof(QuickJobTimeReportDTO.PeriodStart)}, "
+ $"	max(Convert(varchar(10),isnull( te.Date,@WeekEnd),101)) as {nameof(QuickJobTimeReportDTO.PeriodEnd)},    "
+ $"	COALESCE(e.Last,'') + ', ' + COALESCE(e.First,'')  as  {nameof(QuickJobEmployees.EmployeeName)}, "
+ $"	te.EmployeeId as {nameof(QuickJobEmployees.EmployeeId)}, ISNULL(e.IsExempt, 0) as {nameof(QuickJobEmployees.IsExempt)}, YEAR(te.Date) as WorkYear, "
+ $"	j.JobCode  as  {nameof(QuickJobTimeReportDTO.JobCode)}, "
+ $"	j.JobName as  {nameof(QuickJobTimeReportDTO.JobName)},"
+ $"	c.ClientName as  {nameof(QuickJobTimeReportDTO.ClientName)}, "
+ $"    s.SiteName as  {nameof(QuickJobTimeReportDTO.SiteName)}, "
+ $"	jt.LegacyCode + ' - ' + jt.[Name] as {nameof(QuickJobEmployees.TaskName)}, "
+ $"	tc.Name as {nameof(QuickJobEmployees.TaskCategory)}, "
+ $"	isnull(sum(te.hours),0) as {nameof(QuickJobEmployees.Regular)}, "
+ $"    isnull(sum(te.overtimehours),0) as {nameof(QuickJobEmployees.Overtime)}, "
+ $"	isnull(sum(te.hours),0) + isnull(sum(te.overtimehours),0) as  {nameof(QuickJobEmployees.Combined)}"
+

@"
from 
    dbo.Jobs j
    inner join dbo.Clients c
        on c.ClientId = j.ClientId
	left outer join [dbo].TimeEntries te
		on j.JobId = te.JobId
    left outer join [dbo].Employees e
		on e.EmployeeId = te.EmployeeId
    inner join dbo.[Sites] s
	    on j.SiteId = s.SiteID
	left outer join dbo.JobTasks jt
		on jt.JobTaskId = te.TaskId
    inner join dbo.TaskCategories tc
	    on tc.TaskCategoryId = jt.TaskCategoryId
where 
	(@JobId is null Or te.JobId = @JobId) and
	te.Date >= @WeekStart and te.Date <= @WeekEnd and
    ISNULL(e.[UserName],'') != 'admin@company.com' and
    (@LimitToEmployeeId is null OR @LimitToEmployeeId = te.EmployeeId)
  group by tc.Name,s.SiteName, te.EmployeeId, e.IsExempt, YEAR(te.Date),
j.JobCode, 
COALESCE(e.Last,'') + ', ' + COALESCE(e.First,'') , 
j.JobName, c.ClientName , 
jt.LegacyCode + ' - ' + jt.[Name], 
j.JobId




Select 
    'Time And Expense Expenditures' as [name]
    ,SUM(ISNULL(e.Amount,0)) as amount
    from dbo.Jobs j
inner join dbo.TimeAndExpenceExpenditures e
on e.JobId = j.JobId
where WeekId BETWEEN @WeekIdStartInclusive AND @WeekIdEndInclusive
AND (@LimitToEmployeeId is null OR @LimitToEmployeeId = e.EmployeeId)
AND (@JobId is null Or j.JobId = @JobId)    
HAVING SUM(ISNULL(e.Amount,0)) > 0

UNION ALL

select 
    'Company Vehicle Expense' as [name]
    ,SUM(ISNULL((ve.TotalNumberOfDaysUsed * 125)
        + CASE WHEN ve.TotalMiles > 250 
            THEN (ve.TotalMiles * .50) - (250 * .50)
            ELSE 0
            END,0)) as amount
from dbo.Jobs j       
inner join dbo.CompanyVehicleExpenditures ve
on ve.JobId = j.JobId
where WeekId BETWEEN @WeekIdStartInclusive AND @WeekIdEndInclusive
AND (@LimitToEmployeeId is null OR @LimitToEmployeeId = ve.EmployeeId)
AND (@JobId is null Or j.JobId = @JobId)    
HAVING SUM(ISNULL((ve.TotalNumberOfDaysUsed * 125)
        + CASE WHEN ve.TotalMiles > 250 
            THEN (ve.TotalMiles * .50) - (250 * .50)
            ELSE 0
            END,0)) > 0

UNION ALL 

select 
    'Contractor/PO Expense' as [name]
    ,SUM(ISNULL(ce.TotalPOContractAmount,0)) as amount
from dbo.Jobs j       
inner join dbo.ContractorExpenditures ce
on j.JobId = ce.JobId
where WeekId BETWEEN @WeekIdStartInclusive AND @WeekIdEndInclusive
AND (@LimitToEmployeeId is null OR @LimitToEmployeeId = ce.EmployeeId)
AND (@JobId is null Or j.JobId = @JobId)   
HAVING SUM(ISNULL(ce.TotalPOContractAmount,0)) > 0

UNION ALL    

select 
    'Arc Flash Labels Expense' as [name]
    ,SUM(ISNULL(e.TotalLabelsCost,0) + ISNULL(e.TotalPostageCost,0)) as amount
FROM dbo.Jobs j
inner join  dbo.ArcFlashlabelExpenditures e
on j.jobId = e.jobId
where WeekId BETWEEN @WeekIdStartInclusive AND @WeekIdEndInclusive
AND (@LimitToEmployeeId is null OR @LimitToEmployeeId = e.EmployeeId)
AND (@JobId is null Or j.JobId = @JobId)   
HAVING SUM(ISNULL(e.TotalLabelsCost,0) + ISNULL(e.TotalPostageCost,0)) > 0

UNION ALL

select 
    'Miscellaneous Expense' as [name]
    ,SUM(ISNULL(e.Amount,0)) as amount
from dbo.Jobs j
inner join dbo.MiscExpenditures e
on j.JobId = e.JobId
where WeekId BETWEEN @WeekIdStartInclusive AND @WeekIdEndInclusive
AND (@LimitToEmployeeId is null OR @LimitToEmployeeId = e.EmployeeId)
AND (@JobId is null Or j.JobId = @JobId)   
HAVING SUM(ISNULL(e.Amount,0)) > 0 ";

                cmd.Parameters.Add(new SqlParameter("JobId", jobId));
                cmd.Parameters.Add(new SqlParameter("LimitToEmployeeId", SqlDbType.Int) { Value = (object)limitToEmployeeId ?? DBNull.Value });
                cmd.Parameters.Add(new SqlParameter("WeekIdStartInclusive", firstWeek.WeekId.Value));
                cmd.Parameters.Add(new SqlParameter("WeekIdEndInclusive", lastWeek.WeekId.Value));
                cmd.Parameters.Add(new SqlParameter("WeekStart", start));
                cmd.Parameters.Add(new SqlParameter("WeekEnd", SqlDbType.DateTime2) { Value = end.AddTicks(TimeSpan.TicksPerDay - 1) });

                var rdr = cmd.ExecuteReader();

                var map = GetColumnMap(rdr.GetColumnSchema());
                var rpt = new QuickJobTimeReportDTO()
                {
                    PeriodEnd = end,
                    PeriodStart = start,
                    ExpensePeriodStart = firstWeek.WeekStart,
                    ExpensePeriodEnd = lastWeek.WeekEnd,
                    JobCode = job.CoreInfo.JobCode,
                    JobName = job.CoreInfo.JobName,
                    SiteName = job.Site?.SiteName,
                    ClientName = job.Client?.ClientName,
                    Expenses = new Dictionary<string, decimal>()
                };

                var employeeRows = new List<(int WorkYear, QuickJobEmployees Employee)>();
                var workYearOrdinal = rdr.GetOrdinal("WorkYear");

                while (await rdr.ReadAsync())
                {
                    if (rdr.HasRows)
                    {
                        employeeRows.Add((rdr.GetInt32(workYearOrdinal), new QuickJobEmployees()
                        {
                            EmployeeId = rdr.GetInt32(map[nameof(QuickJobEmployees.EmployeeId)]),
                            IsExempt = rdr.GetBoolean(map[nameof(QuickJobEmployees.IsExempt)]),
                            Combined = rdr.GetDecimal(map[nameof(QuickJobEmployees.Combined)]),
                            Regular = rdr.GetDecimal(map[nameof(QuickJobEmployees.Regular)]),
                            Overtime = rdr.GetDecimal(map[nameof(QuickJobEmployees.Overtime)]),
                            EmployeeName = rdr.GetSqlString(map[nameof(QuickJobEmployees.EmployeeName)]).Value,
                            TaskCategory = rdr.GetSqlString(map[nameof(QuickJobEmployees.TaskCategory)]).Value,
                            TaskName = rdr.GetSqlString(map[nameof(QuickJobEmployees.TaskName)]).Value,
                        }));
                    }
                }

                var hourGroups = employeeRows.GroupBy(x => new
                {
                    x.Employee.EmployeeId,
                    x.Employee.IsExempt,
                    x.Employee.EmployeeName,
                    x.Employee.TaskCategory,
                    x.Employee.TaskName
                }).Where(group => group.Sum(x => x.Employee.Combined) > 0).ToArray();
                rpt.Employees = hourGroups.Select(group => new QuickJobEmployees
                {
                    EmployeeId = group.Key.EmployeeId,
                    IsExempt = group.Key.IsExempt,
                    EmployeeName = group.Key.EmployeeName,
                    TaskCategory = group.Key.TaskCategory,
                    TaskName = group.Key.TaskName,
                    Regular = group.Sum(x => x.Employee.Regular),
                    Overtime = group.Sum(x => x.Employee.Overtime),
                    Combined = group.Sum(x => x.Employee.Combined)
                }).ToArray();

                await rdr.NextResultAsync();
                while (await rdr.ReadAsync())
                {
                    rpt.Expenses.Add(rdr.GetString(0), rdr.GetDecimal(1));
                }

                if (canViewCosting)
                {
                    using var db = contextFactory.CreateDb();
                    var scheduleIds = job.CoreInfo.RateChanges.Select(x => x.HourlyRateScheduleId)
                        .Append(job.CoreInfo.HourlyRateScheduleId.GetValueOrDefault()).Where(x => x > 0).Distinct().ToArray();
                    var rates = await db.EmployeeHourlyRates.AsNoTracking()
                        .Where(x => scheduleIds.Contains(x.HourlyRateScheduleId))
                        .ToDictionaryAsync(x => (x.HourlyRateScheduleId, x.EmployeeId), x => x.Rate);
                    rpt.Costing = QuickJobLaborCost.Calculate(job.CoreInfo, rpt, hourGroups.SelectMany(x => x), rates);
                }

                return new ReportDTO<QuickJobTimeReportDTO>()
                {
                    Data = rpt,
                    ReportName = QuickJobTimeReport.QuickJobTimeReportCriteria.QUICKJOBTIMEREPORTNAME,
                    RunSettings =
                new Dictionary<string, string>()
                {
                    { "Generated", $"{DateTimeWithZone.EasternStandardTime.ToShortDateString()} at {DateTimeWithZone.EasternStandardTime.ToShortTimeString()}" },
                    { "Company", $"Orion Engineering Co., Inc." },
                    { "Showing Time From", showAll ? "All Employees" : "Self" },
                }
                };
            }
        }

        private static readonly Dictionary<string, int> ColumnMap = new Dictionary<string, int>();
        private static object reportColumnMapLock = new object();
        private Dictionary<string, int> GetColumnMap(ReadOnlyCollection<DbColumn> cols)
        {
            lock (reportColumnMapLock)
            {
                if (!ColumnMap.Any())
                {
                    var rptPropNames = typeof(QuickJobTimeReportDTO).GetProperties();
                    foreach (var prop in rptPropNames)
                    {
                        var match = cols.SingleOrDefault(x => x.ColumnName == prop.Name);
                        if (match != null)
                        {
                            ColumnMap.Add(prop.Name, match.ColumnOrdinal.Value);
                        }
                    }

                    var empPropNames = typeof(QuickJobEmployees).GetProperties();
                    foreach (var prop in empPropNames)
                    {
                        var match = cols.SingleOrDefault(x => x.ColumnName == prop.Name);
                        if (match != null)
                        {
                            ColumnMap.Add(prop.Name, match.ColumnOrdinal.Value);
                        }
                    }
                }
            }

            return ColumnMap;
        }
    }
}
