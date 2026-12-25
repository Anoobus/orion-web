namespace Orion.Web.DataAccess.EF
{
    public class JobRateChange
    {
        public int JobId { get; set; }
        public Job Job { get; set; }
        public int EffectiveYear { get; set; }
        public int HourlyRateScheduleId { get; set; }
        public HourlyRateSchedule HourlyRateSchedule { get; set; }
    }
}
