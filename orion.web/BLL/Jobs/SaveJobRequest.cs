using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Orion.Web.Jobs;

namespace Orion.Web.BLL.Jobs
{
    public class CreateJobDto
    {
        public int ClientId { get; set; }
        public string JobCode { get; set; }
        public string JobName { get; set; }
        public int SiteId { get; set; }
        public decimal TargetHours { get; set; }
        // Bulk job uploads also return this DTO to authenticated users.
        [JsonIgnore]
        [Display(Name = "Hourly Rates")]
        public int? HourlyRateScheduleId { get; set; }
        [JsonIgnore]
        [Display(Name = "Multiplier")]
        [Range(typeof(decimal), "0.0001", "9999.9999")]
        public decimal? LaborMultiplier { get; set; }
        [JsonIgnore]
        [Display(Name = "Contingency (%)")]
        [Range(typeof(decimal), "0", "100")]
        public decimal? ContingencyPercent { get; set; }
        [JsonIgnore]
        [Display(Name = "Total Budget")]
        [Range(typeof(decimal), "0", "99999999999999.99")]
        public decimal? TotalBudget { get; set; }
        [JsonIgnore]
        public List<JobRateChangeDto> RateChanges { get; set; } = new List<JobRateChangeDto>();
        [JsonIgnore]
        public bool UseAdvancedRates { get; set; }
        public JobStatus JobStatusId { get; set; }
        public int ProjectManagerEmployeeId { get; set; }
    }

    public class UpdateJobDto : CreateJobDto
    {
        public int JobId { get; set; }
        [JsonIgnore]
        public int RateTimelineRevision { get; set; }
    }

    public class JobRateChangeDto
    {
        [Range(1, 9999)]
        public int EffectiveYear { get; set; }

        [Range(1, int.MaxValue)]
        public int HourlyRateScheduleId { get; set; }
    }
}
