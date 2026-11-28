using System.ComponentModel.DataAnnotations;

namespace Usuarios.Api.DTOs
{
    public class CrearPerfilRequest
    {
        [Required]
        public string UsuarioId { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string NombreCompleto { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Correo { get; set; } = string.Empty;

        [MaxLength(30)]
        public string? Telefono { get; set; }

        [MaxLength(250)]
        public string? Direccion { get; set; }
    }

    public class ActualizarPerfilRequest
    {
        [Required]
        [MaxLength(150)]
        public string NombreCompleto { get; set; } = string.Empty;

        [MaxLength(30)]
        public string? Telefono { get; set; }

        [MaxLength(250)]
        public string? Direccion { get; set; }
    }

    public class NotificarCorreoDto
    {
        public string UsuarioId { get; set; } = string.Empty;
        public string Destinatario { get; set; } = string.Empty;
        public string Tipo { get; set; } = string.Empty;
        public string Asunto { get; set; } = string.Empty;
        public string CuerpoHtml { get; set; } = string.Empty;
    }
}
