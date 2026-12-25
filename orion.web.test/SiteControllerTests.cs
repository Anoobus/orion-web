using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Orion.Web.Jobs;
using Orion.Web.UI.Controllers;
using Orion.Web.UI.Models;

namespace Orion.Web.test
{
    [TestClass]
    public class SiteControllerTests
    {
        [TestMethod]
        public async Task BlankSiteNameReturnsToFormWithoutSaving()
        {
            var repository = new Mock<ISitesRepository>(MockBehavior.Strict);
            var controller = CreateController(repository.Object);
            var model = new CreateSiteModel { SiteName = " ", EditJobId = 42 };
            var errors = new List<ValidationResult>();

            Assert.IsFalse(Validator.TryValidateObject(model, new ValidationContext(model), errors, true));

            var result = (ViewResult)await controller.Create(model);

            Assert.AreSame(model, result.Model);
            Assert.IsFalse(controller.ModelState.IsValid);
            repository.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task BlankEditedSiteNameReturnsToFormWithoutSaving()
        {
            var repository = new Mock<ISitesRepository>(MockBehavior.Strict);
            var controller = CreateController(repository.Object);
            var model = new SiteModel { SiteID = 9, SiteName = "  " };

            var result = (ViewResult)await controller.EditSite(model);

            Assert.AreEqual("EditSite", result.ViewName);
            Assert.AreSame(model, result.Model);
            Assert.IsFalse(controller.ModelState.IsValid);
            repository.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task EditingSiteTrimsTheNameBeforeSaving()
        {
            var repository = new Mock<ISitesRepository>();
            var mapper = new Mock<IMapper>();
            var model = new SiteModel { SiteID = 9, SiteName = " Named site " };
            mapper.Setup(map => map.Map<SiteDTO>(model))
                .Returns(() => new SiteDTO { SiteID = model.SiteID, SiteName = model.SiteName });
            repository.Setup(repo => repo.Save(It.Is<SiteDTO>(site => site.SiteID == 9 && site.SiteName == "Named site")))
                .Returns(Task.CompletedTask);
            var controller = CreateController(repository.Object, mapper.Object);

            var result = (RedirectToActionResult)await controller.EditSite(model);

            Assert.AreEqual(nameof(SiteController.ListSites), result.ActionName);
            repository.VerifyAll();
        }

        [TestMethod]
        public async Task CreatingSiteFromEditJobWaitsForSaveBeforeReturningToJob()
        {
            var repository = new Mock<ISitesRepository>();
            var save = new TaskCompletionSource<int>();
            repository.Setup(repo => repo.Create(It.Is<SiteDTO>(site => site.SiteName == "New site")))
                .Returns(save.Task);
            var controller = CreateController(repository.Object);

            var creating = controller.Create(new CreateSiteModel { SiteName = " New site ", EditJobId = 42 });

            Assert.IsFalse(creating.IsCompleted);
            save.SetResult(17);
            var result = (RedirectToActionResult)await creating;

            Assert.AreEqual("Jobs", result.ControllerName);
            Assert.AreEqual(nameof(JobsController.Edit), result.ActionName);
            Assert.AreEqual(42, result.RouteValues["id"]);
        }

        [TestMethod]
        public async Task FailedSavePreservesTheFormAndShowsAnError()
        {
            var repository = new Mock<ISitesRepository>();
            repository.Setup(repo => repo.Create(It.IsAny<SiteDTO>()))
                .ThrowsAsync(new DbUpdateException("Test save failure."));
            var controller = CreateController(repository.Object);
            var model = new CreateSiteModel { SiteName = "New site", EditJobId = 42 };

            var result = (ViewResult)await controller.Create(model);

            Assert.AreSame(model, result.Model);
            Assert.IsFalse(controller.ModelState.IsValid);
        }

        private static SiteController CreateController(ISitesRepository repository, IMapper mapper = null) =>
            new SiteController(repository, mapper ?? Mock.Of<IMapper>(), NullLogger<SiteController>.Instance);
    }
}
