using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Orion.Web.BLL.Jobs;
using Orion.Web.Clients;
using Orion.Web.Common;
using Orion.Web.DataAccess.EF;
using Orion.Web.Employees;
using Orion.Web.Notifications;
using Orion.Web.TimeEntries;
using Orion.Web.UI.Models;

namespace Orion.Web.Jobs
{
    [Authorize]
    public class JobsController : Controller
    {
        private readonly IClientsRepository clientRepository;
        private readonly IJobsRepository _jobsRepository;
        private readonly IEmployeeRepository _employeeRepository;
        private readonly ISitesRepository siteRepository;
        private readonly ITimeService timeService;
        private readonly ISessionAdapter sessionAdapter;
        private readonly IMapper _mapper;
        private readonly OrionDbContext db;

        public JobsController(
            IClientsRepository clientRepository,
            IJobsRepository jobsRepository,
            IEmployeeRepository employeeRepository,
            ISitesRepository siteRepository,
            ITimeService timeService,
            ISessionAdapter sessionAdapter,
            IMapper mapper,
            OrionDbContext db)
        {
            this.clientRepository = clientRepository;
            this._jobsRepository = jobsRepository;
            this._employeeRepository = employeeRepository;
            this.siteRepository = siteRepository;
            this.timeService = timeService;
            this.sessionAdapter = sessionAdapter;
            _mapper = mapper;
            this.db = db;
        }

        public ActionResult Index()
        {
            if (User.IsInRole(UserRoleName.Admin))
            {
                return View("Index");
            }
            else
            {
                return RedirectToAction(nameof(List));
            }
        }

        public async System.Threading.Tasks.Task<ActionResult> List()
        {
            var isAdmin = User.IsInRole(UserRoleName.Admin);
            var jobs = await _jobsRepository.GetAsync();
            if (!isAdmin)
            {
                jobs = jobs.Where(x => x.JobStatusId == JobStatus.Enabled).ToList();
            }

            var myJobs = await _jobsRepository.GetAsync(await sessionAdapter.EmployeeIdAsync());
            var availableClients = await clientRepository.GetAllClients();
            var availableSites = await siteRepository.GetAll();
            var allEmployees = await _employeeRepository.GetAllEmployees();
            var models = jobs.OrderBy(x => x.JobCode).Select(job =>
            {
                var details = new JobModelDetail
                {
                    Client = _mapper.Map<ClientModel>(availableClients.SingleOrDefault(z => z.ClientId == job.ClientId)),
                    Site = _mapper.Map<SiteModel>(availableSites.SingleOrDefault(z => z.SiteID == job.SiteId)),
                    ProjectManager = _mapper.Map<ProjectManagerModel>(allEmployees.SingleOrDefault(z => z.EmployeeId == job.ProjectManagerEmployeeId))
                };
                return (job, details);
            }).ToList();
            var vm = new JobListViewModel()
            {
                AllJobsWithAssociationStatus = models.OrderBy(x => x.job.JobCode)
                                                   .ToDictionary(x => x, x => myJobs.Any(z => z.JobId == x.job.JobId)),
            };
            return View("ListJobs", vm);
        }

        public async System.Threading.Tasks.Task<ActionResult> AddJobForCurrentUser(int id)
        {
            var me = await _employeeRepository.GetSingleEmployeeAsync(User.Identity.Name);
            me.AssignJobs.Add(id);
            _employeeRepository.Save(me);
            var employeeName = User.Identity.Name;
            NotificationsController.AddNotification(User.Identity.Name, "Job Added");
            return RedirectToAction(nameof(List));
        }

        [Authorize(Roles = UserRoleName.Admin)]
        public async Task<ActionResult> CloseJob(int id)
        {
            var job = await _jobsRepository.GetForJobId(id);
            job.CoreInfo.JobStatusId = JobStatus.Archived;
            await _jobsRepository.Update(job.CoreInfo);
            NotificationsController.AddNotification(User.Identity.Name, $"Job {job.CoreInfo.FullJobCodeWithName} has been closed");
            return RedirectToAction(nameof(List));
        }

        public async System.Threading.Tasks.Task<ActionResult> RemoveJobForCurrentUser(int id)
        {
            var me = await _employeeRepository.GetSingleEmployeeAsync(User.Identity.Name);
            if (me.AssignJobs.Contains(id))
            {
                me.AssignJobs.Remove(id);
            }

            _employeeRepository.Save(me);

            NotificationsController.AddNotification(User.SafeUserName(), $"Removed from my jobs");
            return RedirectToAction(nameof(List));
        }

        [Authorize(Roles = UserRoleName.Admin)]
        public async System.Threading.Tasks.Task<ActionResult> Edit(int id)
        {
            var job = (await _jobsRepository.GetForJobId(id))?.CoreInfo;
            if (job == null)
                return NotFound();

            var model = new EditJobViewModel
            {
                Job = job,
                SelectedJobStatusId = (int)job.JobStatusId,
                SelectedProjectManagerEmployeeId = job.ProjectManagerEmployeeId,
                SelectedClientId = job.ClientId,
                SelectedSiteId = job.SiteId
            };
            return await EditForm(model, await AvailableRateSchedules(AssignedScheduleIds(job)), job, await JobRateYears(job));
        }

        [Authorize(Roles = UserRoleName.Admin)]
        public async Task<ActionResult> Create()
        {
            var schedules = await AvailableRateSchedules();
            var currentYear = DateTimeWithZone.EasternStandardTime.Year;
            var model = new CreateJobViewModel
            {
                Job = new CoreJobDto
                {
                    HourlyRateScheduleId = schedules.FirstOrDefault(x => x.Year == currentYear && x.Kind == HourlyRateKind.Normal)?.HourlyRateScheduleId,
                    LaborMultiplier = 3m,
                    ContingencyPercent = 10m
                }
            };
            return await CreateForm(model, schedules, currentYear);
        }

        [Authorize(Roles = UserRoleName.Admin)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(CreateJobViewModel jobToCreate)
        {
            if (jobToCreate.Job == null)
                return BadRequest();

            var schedules = await AvailableRateSchedules();
            var currentYear = DateTimeWithZone.EasternStandardTime.Year;
            ValidateRateSettings(jobToCreate.Job, schedules, new[] { currentYear });
            ValidateCosting(jobToCreate.Job, schedules, requireSchedule: true);
            if (!ModelState.IsValid)
                return await CreateForm(jobToCreate, schedules, currentYear, fromPost: true);

            var createDto = new CreateJobDto()
            {
                ClientId = jobToCreate.SelectedClientId,
                JobCode = jobToCreate.Job.JobCode,
                JobName = jobToCreate.Job.JobName,
                JobStatusId = (JobStatus)jobToCreate.SelectedJobStatusId,
                ProjectManagerEmployeeId = jobToCreate.SelectedProjectManagerEmployeeId,
                SiteId = jobToCreate.SelectedSiteId,
                HourlyRateScheduleId = jobToCreate.Job.HourlyRateScheduleId,
                UseAdvancedRates = jobToCreate.Job.UseAdvancedRates,
                RateChanges = jobToCreate.Job.RateChanges,
                LaborMultiplier = jobToCreate.Job.LaborMultiplier,
                ContingencyPercent = jobToCreate.Job.ContingencyPercent,
                TotalBudget = jobToCreate.Job.TotalBudget
            };

            await _jobsRepository.Create(createDto);
            NotificationsController.AddNotification(User.SafeUserName(), $"Sucessfully created {jobToCreate.Job.FullJobCodeWithName}");
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = UserRoleName.Admin)]
        public async System.Threading.Tasks.Task<ActionResult> Edit(EditJobViewModel model)
        {
            if (model.Job == null)
                return BadRequest();

            var jobSaved = (await _jobsRepository.GetForJobId(model.Job.JobId))?.CoreInfo;
            if (jobSaved == null)
                return NotFound();

            var schedules = await AvailableRateSchedules(AssignedScheduleIds(jobSaved));
            var rateYears = await JobRateYears(jobSaved);
            ValidateRateSettings(model.Job, schedules, rateYears, jobSaved.HourlyRateScheduleId);
            ValidateCosting(model.Job, schedules, requireSchedule: jobSaved.HourlyRateScheduleId.HasValue || model.Job.UseAdvancedRates);
            if (model.Job.RateTimelineRevision != jobSaved.RateTimelineRevision)
                ModelState.AddModelError(string.Empty, "This job’s rate settings changed. Reload Edit Job before saving.");

            if (!ModelState.IsValid)
                return await EditForm(model, schedules, jobSaved, rateYears, fromPost: true);

            jobSaved.JobName = model.Job.JobName;
            jobSaved.HourlyRateScheduleId = model.Job.HourlyRateScheduleId;
            jobSaved.RateChanges = model.Job.RateChanges;
            jobSaved.UseAdvancedRates = model.Job.UseAdvancedRates;
            jobSaved.LaborMultiplier = model.Job.LaborMultiplier;
            jobSaved.ContingencyPercent = model.Job.ContingencyPercent;
            jobSaved.TotalBudget = model.Job.TotalBudget;
            jobSaved.JobStatusId = (JobStatus)model.SelectedJobStatusId;
            jobSaved.ProjectManagerEmployeeId = model.SelectedProjectManagerEmployeeId;
            jobSaved.ClientId = model.SelectedClientId;
            jobSaved.SiteId = model.SelectedSiteId;
            jobSaved.JobCode = model.Job.JobCode;
            try
            {
                await _jobsRepository.Update(jobSaved, updateCosting: true);
            }
            catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
                (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException sql && sql.Number is 2601 or 2627))
            {
                ModelState.AddModelError(string.Empty, "This job’s rate settings changed. Reload Edit Job before saving.");
                return await EditForm(model, schedules, jobSaved, rateYears, fromPost: true);
            }

            NotificationsController.AddNotification(User.SafeUserName(), $"Updated {jobSaved.FullJobCodeWithName}");
            return RedirectToAction(nameof(Index));
        }

        private async Task<ActionResult> CreateForm(CreateJobViewModel model, HourlyRateSchedule[] schedules, int currentYear, bool fromPost = false)
        {
            model.AvailableClients = LabelUnnamedClients(await clientRepository.GetAllClients());
            model.AvailableSites = LabelUnnamedSites(await siteRepository.GetAll());
            model.AvailableJobStatus = await _jobsRepository.GetUsageStatusAsync();
            model.AvailableProjectManagers = await ProjectManagers();
            model.HourlyRateOptions = RateOptions(schedules);
            model.RateSettings = BuildRateSettings(model.Job, new[] { currentYear }, null, fromPost);
            return View("CreateJob", model);
        }

        private async Task<ActionResult> EditForm(
            EditJobViewModel model,
            HourlyRateSchedule[] schedules,
            CoreJobDto savedJob,
            int[] rateYears,
            bool fromPost = false)
        {
            model.AvailableClients = LabelUnnamedClients(_mapper.Map<IEnumerable<ClientModel>>(await clientRepository.GetAllClients()));
            model.AvailableSites = LabelUnnamedSites(_mapper.Map<IEnumerable<SiteModel>>(await siteRepository.GetAll()));
            model.AvailableJobStatus = await _jobsRepository.GetUsageStatusAsync();
            model.AvailableProjectManagers = await ProjectManagers();
            model.HourlyRateOptions = RateOptions(schedules);
            model.RateSettings = BuildRateSettings(model.Job, rateYears, savedJob, fromPost);
            return View("EditJob", model);
        }

        private static IEnumerable<ClientDTO> LabelUnnamedClients(IEnumerable<ClientDTO> clients)
        {
            foreach (var client in clients)
            {
                if (string.IsNullOrWhiteSpace(client.ClientName))
                    client.ClientName = $"Unnamed client {client.ClientId}";
            }

            return clients;
        }

        private static IEnumerable<SiteDTO> LabelUnnamedSites(IEnumerable<SiteDTO> sites)
        {
            foreach (var site in sites)
            {
                if (string.IsNullOrWhiteSpace(site.SiteName))
                    site.SiteName = $"Unnamed site {site.SiteID}";
            }

            return sites;
        }

        private static IEnumerable<ClientModel> LabelUnnamedClients(IEnumerable<ClientModel> clients)
        {
            foreach (var client in clients)
            {
                if (string.IsNullOrWhiteSpace(client.ClientName))
                    client.ClientName = $"Unnamed client {client.ClientId}";
            }

            return clients;
        }

        private static IEnumerable<SiteModel> LabelUnnamedSites(IEnumerable<SiteModel> sites)
        {
            foreach (var site in sites)
            {
                if (string.IsNullOrWhiteSpace(site.SiteName))
                    site.SiteName = $"Unnamed site {site.SiteID}";
            }

            return sites;
        }

        private static JobRateSettings BuildRateSettings(CoreJobDto job, int[] rateYears, CoreJobDto savedJob, bool fromPost)
        {
            var displayYears = rateYears.Select(year =>
            {
                var selection = fromPost && job.UseAdvancedRates
                    ? job.RateChanges.FirstOrDefault(x => x.EffectiveYear == year)?.HourlyRateScheduleId
                    : (savedJob ?? job).RateScheduleForYear(year);
                var carried = savedJob?.UseAdvancedRates == true && !savedJob.RateChanges.Any(x => x.EffectiveYear == year);
                return new JobRateYear(year, selection, carried);
            }).ToArray();
            var currentYear = DateTimeWithZone.EasternStandardTime.Year;
            var forwardYear = Math.Min(9999, Math.Max(currentYear, rateYears[^1] + 1));
            return new JobRateSettings(displayYears, forwardYear, displayYears[^1].ScheduleId, savedJob?.UseAdvancedRates == true);
        }

        private async Task<int[]> JobRateYears(CoreJobDto job)
        {
            var bookedYears = await db.TimeEntries.Where(x => x.JobId == job.JobId)
                .GroupBy(x => x.Date.Year).Where(group => group.Sum(x => x.Hours + x.OvertimeHours) > 0)
                .Select(group => group.Key).ToArrayAsync();

            // Preserve explicit years configured before the booked-year workflow.
            return bookedYears.Union(job.RateChanges.Select(x => x.EffectiveYear))
                .DefaultIfEmpty(DateTimeWithZone.EasternStandardTime.Year).OrderBy(x => x).ToArray();
        }

        private async Task<IEnumerable<ProjectManagerDTO>> ProjectManagers() =>
            (await _employeeRepository.GetAllEmployees()).Select(x => new ProjectManagerDTO
            {
                EmployeeId = x.EmployeeId,
                EmployeeName = $"{x.Last}, {x.First}"
            });

        private static int[] AssignedScheduleIds(CoreJobDto job) =>
            job.RateChanges.Select(x => x.HourlyRateScheduleId).Append(job.HourlyRateScheduleId.GetValueOrDefault()).Distinct().ToArray();

        private async Task<HourlyRateSchedule[]> AvailableRateSchedules(int[] assignedScheduleIds = null)
        {
            var employees = db.HourlyRateEmployees();
            var ready = db.HourlyRateSchedules.LatestByYearAndKind()
                .Where(schedule => employees.Any() && !employees.Any(employee =>
                    !schedule.Rates.Any(rate => rate.EmployeeId == employee.EmployeeId)));
            if (assignedScheduleIds?.Length > 0)
                ready = ready.Union(db.HourlyRateSchedules.Where(x => assignedScheduleIds.Contains(x.HourlyRateScheduleId)));

            return await ready.AsNoTracking()
                .OrderByDescending(x => x.Year).ThenBy(x => x.Kind).ThenByDescending(x => x.Version).ToArrayAsync();
        }

        private static IEnumerable<SelectListItem> RateOptions(IEnumerable<HourlyRateSchedule> schedules) =>
            schedules.GroupBy(x => new { x.Year, x.Kind }).SelectMany(group => group.Select((schedule, index) =>
                new SelectListItem(
                    index == 0 ? schedule.Label : $"{schedule.Label} (currently assigned)",
                    schedule.HourlyRateScheduleId.ToString())));

        private void ValidateRateSettings(CoreJobDto job, HourlyRateSchedule[] schedules, int[] years, int? savedScheduleId = null)
        {
            if (!job.UseAdvancedRates)
            {
                job.RateChanges.Clear();
                return;
            }

            ModelState.Remove("Job.HourlyRateScheduleId");
            var availableIds = schedules.Select(x => x.HourlyRateScheduleId).ToHashSet();
            if (!job.RateChanges.Select(x => x.EffectiveYear).OrderBy(x => x).SequenceEqual(years) ||
                job.RateChanges.Any(x => !availableIds.Contains(x.HourlyRateScheduleId)))
            {
                ModelState.AddModelError("Job.RateChanges", "Select an available schedule for each year shown.");
            }

            // Keep the existing fallback, or use the first year's selection when assigning rates for the first time.
            job.HourlyRateScheduleId = savedScheduleId ?? job.RateChanges.OrderBy(x => x.EffectiveYear)
                .FirstOrDefault(x => availableIds.Contains(x.HourlyRateScheduleId))?.HourlyRateScheduleId;
        }

        private void ValidateCosting(CoreJobDto job, IEnumerable<HourlyRateSchedule> schedules, bool requireSchedule)
        {
            if (job.HourlyRateScheduleId.HasValue)
            {
                if (!schedules.Any(x => x.HourlyRateScheduleId == job.HourlyRateScheduleId))
                    ModelState.AddModelError("Job.HourlyRateScheduleId", "Select an available rate schedule.");

                if (!job.LaborMultiplier.HasValue)
                    ModelState.AddModelError("Job.LaborMultiplier", "Enter a multiplier.");

                if (!job.ContingencyPercent.HasValue)
                    ModelState.AddModelError("Job.ContingencyPercent", "Enter a contingency percentage.");
            }
            else if (requireSchedule || job.LaborMultiplier.HasValue || job.ContingencyPercent.HasValue || job.TotalBudget.HasValue)
            {
                ModelState.AddModelError("Job.HourlyRateScheduleId", "Select an available hourly rate schedule.");
            }

            ValidatePrecision(job.LaborMultiplier, 4, "Job.LaborMultiplier");
            ValidatePrecision(job.ContingencyPercent, 4, "Job.ContingencyPercent");
            ValidatePrecision(job.TotalBudget, 2, "Job.TotalBudget");
        }

        private void ValidatePrecision(decimal? value, int digits, string field)
        {
            if (value.HasValue && decimal.Round(value.Value, digits) != value.Value)
                ModelState.AddModelError(field, $"Enter a value with up to {digits} decimal places.");
        }
    }
}
