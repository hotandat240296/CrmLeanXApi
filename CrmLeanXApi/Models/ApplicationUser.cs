using Microsoft.AspNetCore.Identity;

namespace CrmLeanXApi.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? FullName { get; set; }
    }
}
