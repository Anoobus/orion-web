using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orion.Web.Employees;
using Orion.Web.Jobs;
using Orion.Web.Notifications;
using Orion.Web.UI.Models;


namespace Orion.Web.UI.Controllers
{
    [Authorize(Roles = UserRoleName.Admin)]
    public class SiteController : Controller
    {
        private readonly ISitesRepository siteService;
        private readonly IMapper _mapper;
        private readonly ILogger<SiteController> logger;

        public SiteController(ISitesRepository siteService, IMapper mapper, ILogger<SiteController> logger)
        {
            this.siteService = siteService;
            _mapper = mapper;
            this.logger = logger;
        }

        // GET: Client
        public ActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public ActionResult Create(int? editJobId = null)
        {
            return View("Create", new CreateSiteModel { EditJobId = editJobId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(CreateSiteModel model)
        {
            if (model.SiteName != null)
                model.SiteName = model.SiteName.Trim();

            if (string.IsNullOrWhiteSpace(model.SiteName))
            {
                if (!ModelState.ContainsKey(nameof(CreateSiteModel.SiteName)))
                    ModelState.AddModelError(nameof(CreateSiteModel.SiteName), "Enter a site name.");
                return View("Create", model);
            }

            if (!ModelState.IsValid)
                return View("Create", model);

            var site = new SiteDTO { SiteName = model.SiteName };
            try
            {
                await siteService.Create(site);
            }
            catch (DbUpdateException ex)
            {
                logger.LogError(ex, "Failed to create a site.");
                ModelState.AddModelError(string.Empty, "The site could not be saved. Try again.");
                return View("Create", model);
            }

            NotificationsController.AddNotification(User.SafeUserName(), $"{site.SiteName} has been created.");
            return model.EditJobId.HasValue
                ? RedirectToAction(nameof(JobsController.Edit), "Jobs", new { id = model.EditJobId.Value })
                : RedirectToAction(nameof(ListSites));
        }

         public async Task<ActionResult> ListSites()
        {
            var sites = await siteService.GetAll();
            return View("ListSites", new SiteListModel() { Sites = _mapper.Map<IEnumerable<SiteModel>>(sites) });
        }

        public async Task<ActionResult> EditSite(int siteId)
        {
            var site = await siteService.GetSite(siteId);
            if (site == null)
                return NotFound();

            return View("EditSite", _mapper.Map<SiteModel>(site));
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> EditSite(SiteModel site)
        {
            if (site.SiteName != null)
                site.SiteName = site.SiteName.Trim();

            if (string.IsNullOrWhiteSpace(site.SiteName))
            {
                if (!ModelState.ContainsKey(nameof(SiteModel.SiteName)))
                    ModelState.AddModelError(nameof(SiteModel.SiteName), "Enter a site name.");
                return View("EditSite", site);
            }

            if (!ModelState.IsValid)
                return View("EditSite", site);

            await siteService.Save(_mapper.Map<SiteDTO>(site));
            NotificationsController.AddNotification(this.User.SafeUserName(), $"{site.SiteName} was updated");
            return RedirectToAction(nameof(ListSites));
        }

        public async Task<ActionResult> DeleteSite(int siteId)
        {
            try
            {
                await siteService.Delete(siteId);
                NotificationsController.AddNotification(this.User.SafeUserName(), $"Site was deleted");
            } catch(InvalidOperationException ex)
            {
                 NotificationsController.AddNotification(this.User.SafeUserName(), $"Site was not deleted; {ex.Message}");
            }
            
            return RedirectToAction(nameof(ListSites));
        }
    }
}
