using System.ComponentModel.DataAnnotations;

namespace Orion.Web.UI.Models
{
    public class CreateClientModel
    {
        [Display(Name = "Client Name")]
        [Required(ErrorMessage = "Enter a client name.")]
        public string ClientName { get; set; }

        public int? EditJobId { get; set; }

        public bool ReturnToCreateJob { get; set; }
    }
}
