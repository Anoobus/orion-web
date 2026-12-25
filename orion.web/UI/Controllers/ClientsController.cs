using System.Collections.Generic;
using System.Threading.Tasks;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orion.Web.Clients;
using Orion.Web.Employees;
using Orion.Web.Jobs;
using Orion.Web.Notifications;
using Orion.Web.UI.Models;

namespace Orion.Web.UI.Controllers
{
    [Authorize(Roles = UserRoleName.Admin)]
    public class ClientsController : Controller
    {
        private readonly IClientsRepository _clientRepository;
        private readonly IMapper _mapper;
        private readonly ILogger<ClientsController> _logger;

        public ClientsController(IClientsRepository clientRepository, IMapper mapper, ILogger<ClientsController> logger)
        {
            this._clientRepository = clientRepository;
            _mapper = mapper;
            _logger = logger;
        }

        [HttpGet]
        public ActionResult Create(int? editJobId = null, bool returnToCreateJob = false)
        {
            return View("CreateClient", new CreateClientModel
            {
                EditJobId = editJobId,
                ReturnToCreateJob = returnToCreateJob
            });
        }

        public async Task<ActionResult> ListClients()
        {
            var clients = await _clientRepository.GetAllClients();
            return View("ListClients", new ClientListModel() { Clients = _mapper.Map<IEnumerable<ClientModel>>(clients) });
        }

        public async Task<ActionResult> EditClient(int clientId)
        {
            var client = await _clientRepository.GetClient(clientId);
            if (client == null)
                return NotFound();

            return View("EditClient", _mapper.Map<ClientModel>(client));
        }

        public async Task<ActionResult> DeleteClient(int clientId)
        {
            await _clientRepository.Delete(clientId);
            return RedirectToAction(nameof(ListClients));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> EditClient(ClientModel client)
        {
            if (client.ClientName != null)
                client.ClientName = client.ClientName.Trim();

            if (string.IsNullOrWhiteSpace(client.ClientName))
            {
                if (!ModelState.ContainsKey(nameof(ClientModel.ClientName)))
                    ModelState.AddModelError(nameof(ClientModel.ClientName), "Enter a client name.");
                return View("EditClient", client);
            }

            if (!ModelState.IsValid)
                return View("EditClient", client);

            await _clientRepository.Save(_mapper.Map<ClientDTO>(client));
            NotificationsController.AddNotification(this.User.SafeUserName(), $"{client.ClientName} was updated");
            return RedirectToAction(nameof(ListClients));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(CreateClientModel model)
        {
            if (model.ClientName != null)
                model.ClientName = model.ClientName.Trim();

            if (string.IsNullOrWhiteSpace(model.ClientName))
            {
                if (!ModelState.ContainsKey(nameof(CreateClientModel.ClientName)))
                    ModelState.AddModelError(nameof(CreateClientModel.ClientName), "Enter a client name.");
                return View("CreateClient", model);
            }

            if (!ModelState.IsValid)
                return View("CreateClient", model);

            var client = new ClientDTO { ClientName = model.ClientName };
            try
            {
                await _clientRepository.Save(client);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Failed to create a client.");
                ModelState.AddModelError(string.Empty, "The client could not be saved. Try again.");
                return View("CreateClient", model);
            }

            NotificationsController.AddNotification(User.SafeUserName(), $"{client.ClientName} has been created.");
            if (model.EditJobId.HasValue)
                return RedirectToAction(nameof(JobsController.Edit), "Jobs", new { id = model.EditJobId.Value });

            if (model.ReturnToCreateJob)
                return RedirectToAction(nameof(JobsController.Create), "Jobs");

            return RedirectToAction(nameof(Create));
        }
    }
}
