using System.ComponentModel.DataAnnotations;

namespace Usuarios.Api.Models
{
    public class Perfil
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string UsuarioId { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string NombreCompleto { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string Correo { get; set; } = string.Empty;

        [MaxLength(30)]
        public string? Telefono { get; set; }

        [MaxLength(250)]
        public string? Direccion { get; set; }

        public DateTime FechaCreacionUtc { get; set; } = DateTime.UtcNow;

        public DateTime? FechaActualizacionUtc { get; set; }
    }
}
