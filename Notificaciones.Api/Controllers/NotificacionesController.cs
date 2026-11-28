using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Data;
using Notificaciones.Api.DTOs;
using Notificaciones.Api.Models;
using Notificaciones.Api.Services;

namespace Notificaciones.Api.Controllers
{
    [ApiController]
    [Route("api/notificaciones")]
    public class NotificacionesController : ControllerBase
    {
        private readonly NotificacionesDbContext _db;
        private readonly EmailService _emailService;
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;

        public NotificacionesController(
            NotificacionesDbContext db,
            EmailService emailService,
            IConfiguration config,
            IWebHostEnvironment env)
        {
            _db = db;
            _emailService = emailService;
            _config = config;
            _env = env;
        }

        private bool ValidarServicioAutorizado()
        {
            var apiKeyEsperada = _config["ServiceAuth:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKeyEsperada))
                return false;

            if (!Request.Headers.TryGetValue("X-Service-Key", out var apiKeyRecibida))
                return false;

            return string.Equals(apiKeyRecibida.ToString(), apiKeyEsperada, StringComparison.Ordinal);
        }

        [HttpPost("enviar")]
        public async Task<IActionResult> Enviar([FromBody] EnviarCorreoRequest request, CancellationToken cancellationToken)
        {
            if (!ValidarServicioAutorizado())
            {
                return Unauthorized(new { mensaje = "No autorizado para consumir el servicio de notificaciones." });
            }

            if (_env.IsDevelopment() &&
                Request.Headers.TryGetValue("X-Simulate-Delay-Ms", out var delayVal) &&
                int.TryParse(delayVal, out var delayMs) &&
                delayMs > 0)
            {
                await Task.Delay(Math.Min(delayMs, 30000), cancellationToken);
            }

            var registro = new EnvioCorreo
            {
                UsuarioId = request.UsuarioId,
                Destinatario = request.Destinatario,
                Tipo = request.Tipo,
                Asunto = request.Asunto,
                FechaEnvioUtc = DateTime.UtcNow
            };

            try
            {
                await _emailService.EnviarAsync(request.Destinatario, request.Asunto, request.CuerpoHtml, cancellationToken);
                registro.Estado = "Enviado";

                _db.EnviosCorreo.Add(registro);
                await _db.SaveChangesAsync(cancellationToken);

                return Ok(new { mensaje = "Correo enviado correctamente.", envioId = registro.Id });
            }
            catch (OperationCanceledException)
            {
                return StatusCode(408, new { mensaje = "La solicitud de envío fue cancelada o excedió el tiempo de espera." });
            }
            catch (Exception ex)
            {
                registro.Estado = "Fallido";
                registro.DetalleError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;

                _db.EnviosCorreo.Add(registro);
                await _db.SaveChangesAsync(CancellationToken.None);

                return StatusCode(502, new { mensaje = "No se pudo enviar el correo mediante el proveedor SMTP." });
            }
        }

        [HttpGet("historial")]
        public async Task<IActionResult> Historial()
        {
            if (!ValidarServicioAutorizado())
            {
                return Unauthorized(new { mensaje = "No autorizado para consultar el historial." });
            }

            var envios = await _db.EnviosCorreo
                .OrderByDescending(e => e.FechaEnvioUtc)
                .Take(50)
                .ToListAsync();

            return Ok(envios);
        }
    }
}
