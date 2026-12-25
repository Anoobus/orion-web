using System.Threading.Tasks;
using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Orion.Web.Clients;
using Orion.Web.UI.Controllers;
using Orion.Web.UI.Models;

namespace Orion.Web.test
{
    [TestClass]
    public class ClientsControllerTests
    {
        [DataTestMethod]
        [DataRow(42, false, "Jobs", "Edit")]
        [DataRow(0, true, "Jobs", "Create")]
        [DataRow(0, false, null, "Create")]
        public async Task CreatingClientWaitsForSaveBeforeReturningToOrigin(
            int editJobId, bool returnToCreateJob, string expectedController, string expectedAction)
        {
            var repository = new Mock<IClientsRepository>();
            var save = new TaskCompletionSource<ClientDTO>();
            repository.Setup(repo => repo.Save(It.Is<ClientDTO>(client => client.ClientName == "New client")))
                .Returns(save.Task);
            var controller = CreateController(repository.Object);
            int? jobId = editJobId == 0 ? null : editJobId;
            var form = (ViewResult)controller.Create(jobId, returnToCreateJob);
            var model = (CreateClientModel)form.Model;
            model.ClientName = " New client ";

            var creating = controller.Create(model);

            Assert.IsFalse(creating.IsCompleted);
            save.SetResult(new ClientDTO { ClientId = 17, ClientName = "New client" });
            var result = (RedirectToActionResult)await creating;
            Assert.AreEqual(expectedController, result.ControllerName);
            Assert.AreEqual(expectedAction, result.ActionName);
            Assert.AreEqual(jobId, result.RouteValues?["id"]);
        }

        [TestMethod]
        public async Task FailedSaveKeepsTheReturnDestination()
        {
            var repository = new Mock<IClientsRepository>();
            repository.Setup(repo => repo.Save(It.IsAny<ClientDTO>()))
                .ThrowsAsync(new DbUpdateException("Test save failure."));
            var controller = CreateController(repository.Object);
            var model = new CreateClientModel { ClientName = "New client", ReturnToCreateJob = true };

            var result = (ViewResult)await controller.Create(model);

            Assert.AreSame(model, result.Model);
            Assert.IsFalse(controller.ModelState.IsValid);
        }

        [TestMethod]
        public async Task BlankClientNameReturnsToFormWithoutSaving()
        {
            var repository = new Mock<IClientsRepository>(MockBehavior.Strict);
            var controller = CreateController(repository.Object);
            var model = new CreateClientModel { ClientName = " ", ReturnToCreateJob = true };

            var result = (ViewResult)await controller.Create(model);

            Assert.AreSame(model, result.Model);
            Assert.IsFalse(controller.ModelState.IsValid);
            repository.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task BlankEditedClientNameReturnsToFormWithoutSaving()
        {
            var repository = new Mock<IClientsRepository>(MockBehavior.Strict);
            var controller = CreateController(repository.Object);
            var model = new ClientModel { ClientId = 4, ClientName = null };

            var result = (ViewResult)await controller.EditClient(model);

            Assert.AreEqual("EditClient", result.ViewName);
            Assert.AreSame(model, result.Model);
            Assert.IsFalse(controller.ModelState.IsValid);
            repository.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task EditingClientTrimsTheNameBeforeSaving()
        {
            var repository = new Mock<IClientsRepository>();
            var mapper = new Mock<IMapper>();
            var model = new ClientModel { ClientId = 4, ClientName = " Named client " };
            mapper.Setup(map => map.Map<ClientDTO>(model))
                .Returns(() => new ClientDTO { ClientId = model.ClientId, ClientName = model.ClientName });
            repository.Setup(repo => repo.Save(It.Is<ClientDTO>(client => client.ClientId == 4 && client.ClientName == "Named client")))
                .ReturnsAsync(new ClientDTO { ClientId = 4, ClientName = "Named client" });
            var controller = CreateController(repository.Object, mapper.Object);

            var result = (RedirectToActionResult)await controller.EditClient(model);

            Assert.AreEqual(nameof(ClientsController.ListClients), result.ActionName);
            repository.VerifyAll();
        }

        private static ClientsController CreateController(IClientsRepository repository, IMapper mapper = null) =>
            new ClientsController(repository, mapper ?? Mock.Of<IMapper>(), NullLogger<ClientsController>.Instance);
    }
}
