using System;
using System.Collections.Generic;

namespace Orion.Web.Reports
{
    public class QuickJobTimeReportDTO
    {
        public string JobCode { get; set; }
        public string JobName { get; set; }
        public string SiteName { get; set; }
        public string ClientName { get; set; }

        public IEnumerable<QuickJobEmployees> Employees { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public Dictionary<string, decimal> Expenses { get; set; }
        public DateTime ExpensePeriodStart { get; set; }
        public DateTime ExpensePeriodEnd { get; set; }
        public QuickJobCosting Costing { get; set; }
    }

    public class QuickJobEmployees
    {
        public int EmployeeId { get; set; }
        public bool IsExempt { get; set; }
        public string EmployeeName { get; set; }
        public decimal Regular { get; set; }
        public decimal Overtime { get; set; }
        public decimal Combined { get; set; }
        public string TaskCategory { get; set; }
        public string TaskName { get; set; }
    }

    public class QuickJobCosting
    {
        public decimal? Multiplier { get; set; }
        public decimal? ContingencyPercent { get; set; }
        public decimal? TotalBudget { get; set; }
        public decimal? Labor { get; set; }
        public decimal? GrandTotal { get; set; }
        public string Issue { get; set; }
    }
}
