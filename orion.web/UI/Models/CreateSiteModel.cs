using System.ComponentModel.DataAnnotations;

namespace Orion.Web.UI.Models
{
    public class CreateSiteModel
    {
        [Display(Name = "Site Name")]
        [Required(ErrorMessage = "Enter a site name.")]
        public string SiteName { get; set; }

        public int? EditJobId { get; set; }
    }
}
