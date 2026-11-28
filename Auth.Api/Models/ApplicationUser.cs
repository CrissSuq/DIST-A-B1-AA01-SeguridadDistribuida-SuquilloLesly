using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string NombreCompleto { get; set; } = string.Empty;
        public bool Activo { get; set; } = true;
        public DateTime FechaRegistroUtc { get; set; } = DateTime.UtcNow;
    }
}
