using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Orion.Web.DataAccess.EF
{
    public class Job
    {
        public int JobId { get; set; }
        public string JobCode { get; set; }
        public string JobName { get; set; }

        public int ClientId { get; set; }
        public Client Client { get; set; }

        public int SiteId { get; set; }
        public Site Site { get; set; }

        public decimal TargetHours { get; set; }
        public int? HourlyRateScheduleId { get; set; }
        public HourlyRateSchedule HourlyRateSchedule { get; set; }
        public ICollection<JobRateChange> RateChanges { get; set; } = new List<JobRateChange>();
        public bool UseAdvancedRates { get; set; }
        public int RateTimelineRevision { get; set; }
        [Precision(8, 4)]
        public decimal? LaborMultiplier { get; set; }
        [Precision(7, 4)]
        public decimal? ContingencyPercent { get; set; }
        [Precision(16, 2)]
        public decimal? TotalBudget { get; set; }
        public int JobStatusId { get; set; }
        public virtual JobStatus JobStatus { get; set; }

        public int EmployeeId { get; set; }
        [ForeignKey("EmployeeId")]
        public virtual Employee ProjectManager { get; set; }
    }
}
