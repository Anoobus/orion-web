using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Orion.Web.UI.Models
{
    public class SiteModel
    {
        public int SiteID { get; set; }

        [DisplayName("Site Name")]
        [Required(AllowEmptyStrings = false, ErrorMessage = "Enter a site name.")]
        public string SiteName { get; set; }
    }
}
