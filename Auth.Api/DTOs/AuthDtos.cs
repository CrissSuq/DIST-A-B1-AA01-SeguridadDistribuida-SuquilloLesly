using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class RegistroRequest
    {
        [Required]
        [MaxLength(150)]
        public string NombreCompleto { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Correo { get; set; } = string.Empty;

        [Required]
        [MinLength(8)]
        public string Contrasena { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(Contrasena), ErrorMessage = "Las contraseñas no coinciden.")]
        public string ConfirmarContrasena { get; set; } = string.Empty;

        [MaxLength(30)]
        public string? Telefono { get; set; }

        [MaxLength(250)]
        public string? Direccion { get; set; }
    }

    public class LoginRequest
    {
        [Required]
        [EmailAddress]
        public string Correo { get; set; } = string.Empty;

        [Required]
        public string Contrasena { get; set; } = string.Empty;
    }

    public class GoogleTokenRequest
    {
        [Required]
        public string IdToken { get; set; } = string.Empty;
    }

    public class RecuperarContrasenaRequest
    {
        [Required]
        [EmailAddress]
        public string Correo { get; set; } = string.Empty;
    }

    public class RestablecerContrasenaRequest
    {
        [Required]
        [EmailAddress]
        public string Correo { get; set; } = string.Empty;

        [Required]
        public string Token { get; set; } = string.Empty;

        [Required]
        [MinLength(8)]
        public string NuevaContrasena { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(NuevaContrasena), ErrorMessage = "Las contraseñas no coinciden.")]
        public string ConfirmarNuevaContrasena { get; set; } = string.Empty;
    }

    public class CambiarContrasenaRequest
    {
        [Required]
        public string ContrasenaActual { get; set; } = string.Empty;

        [Required]
        [MinLength(8)]
        public string NuevaContrasena { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(NuevaContrasena), ErrorMessage = "Las contraseñas no coinciden.")]
        public string ConfirmarNuevaContrasena { get; set; } = string.Empty;
    }

    public class CambiarRolRequest
    {
        [Required]
        public string Rol { get; set; } = string.Empty;
    }

    public class CambiarEstadoRequest
    {
        public bool Activo { get; set; }
    }

    public class CrearPerfilInternoDto
    {
        public string UsuarioId { get; set; } = string.Empty;
        public string NombreCompleto { get; set; } = string.Empty;
        public string Correo { get; set; } = string.Empty;
        public string? Telefono { get; set; }
        public string? Direccion { get; set; }
    }

    public class EnviarCorreoInternoDto
    {
        public string UsuarioId { get; set; } = string.Empty;
        public string Destinatario { get; set; } = string.Empty;
        public string Tipo { get; set; } = string.Empty;
        public string Asunto { get; set; } = string.Empty;
        public string CuerpoHtml { get; set; } = string.Empty;
    }
}
