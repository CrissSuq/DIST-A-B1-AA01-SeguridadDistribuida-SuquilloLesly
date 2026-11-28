using System.ComponentModel.DataAnnotations;

namespace Notificaciones.Api.Models
{
    public class EnvioCorreo
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string UsuarioId { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string Destinatario { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string Tipo { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string Asunto { get; set; } = string.Empty;

        [Required]
        [MaxLength(30)]
        public string Estado { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? DetalleError { get; set; }

        public DateTime FechaEnvioUtc { get; set; } = DateTime.UtcNow;
    }
}
