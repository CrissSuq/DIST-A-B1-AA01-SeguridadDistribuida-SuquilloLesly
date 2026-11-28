using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Usuarios.Api.Data;
using Usuarios.Api.DTOs;
using Usuarios.Api.Models;

namespace Usuarios.Api.Controllers
{
    [ApiController]
    [Route("api/perfiles")]
    public class PerfilesController : ControllerBase
    {
        private readonly UsuariosDbContext _db;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<PerfilesController> _logger;
        private readonly IWebHostEnvironment _env;

        public PerfilesController(
            UsuariosDbContext db,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            ILogger<PerfilesController> logger,
            IWebHostEnvironment env)
        {
            _db = db;
            _config = config;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
            _env = env;
        }

        private string? ObtenerUsuarioIdActual()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("sub");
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

        [HttpPost("interno")]
        public async Task<IActionResult> CrearPerfilInterno([FromBody] CrearPerfilRequest request, CancellationToken cancellationToken)
        {
            if (!ValidarServicioAutorizado())
            {
                return Unauthorized(new { mensaje = "No autorizado para crear perfiles internos." });
            }

            if (_env.IsDevelopment() &&
                Request.Headers.TryGetValue("X-Simulate-Delay-Ms", out var delayVal) &&
                int.TryParse(delayVal, out var delayMs) &&
                delayMs > 0)
            {
                await Task.Delay(Math.Min(delayMs, 30000), cancellationToken);
            }

            var existente = await _db.Perfiles.FirstOrDefaultAsync(p => p.UsuarioId == request.UsuarioId, cancellationToken);
            if (existente != null)
            {
                return Conflict(new { mensaje = "El perfil para este usuario ya existe." });
            }

            var perfil = new Perfil
            {
                UsuarioId = request.UsuarioId,
                NombreCompleto = request.NombreCompleto.Trim(),
                Correo = request.Correo.Trim().ToLowerInvariant(),
                Telefono = request.Telefono?.Trim(),
                Direccion = request.Direccion?.Trim(),
                FechaCreacionUtc = DateTime.UtcNow
            };

            _db.Perfiles.Add(perfil);
            await _db.SaveChangesAsync(cancellationToken);

            return CreatedAtAction(nameof(ObtenerPorUsuarioId), new { usuarioId = perfil.UsuarioId }, perfil);
        }

        [Authorize]
        [HttpGet("mio")]
        public async Task<IActionResult> ObtenerMiPerfil()
        {
            var usuarioId = ObtenerUsuarioIdActual();
            if (string.IsNullOrEmpty(usuarioId))
                return Unauthorized();

            var perfil = await _db.Perfiles.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);
            if (perfil == null)
                return NotFound(new { mensaje = "Perfil no encontrado." });

            return Ok(perfil);
        }

        [Authorize]
        [HttpPut("mio")]
        public async Task<IActionResult> ActualizarMiPerfil([FromBody] ActualizarPerfilRequest request)
        {
            var usuarioId = ObtenerUsuarioIdActual();
            if (string.IsNullOrEmpty(usuarioId))
                return Unauthorized();

            var perfil = await _db.Perfiles.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);
            if (perfil == null)
                return NotFound(new { mensaje = "Perfil no encontrado." });

            perfil.NombreCompleto = request.NombreCompleto.Trim();
            perfil.Telefono = request.Telefono?.Trim();
            perfil.Direccion = request.Direccion?.Trim();
            perfil.FechaActualizacionUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            await NotificarCambioPerfilAsync(perfil);

            return Ok(perfil);
        }

        [Authorize]
        [HttpGet("{usuarioId}")]
        public async Task<IActionResult> ObtenerPorUsuarioId(string usuarioId)
        {
            var usuarioActual = ObtenerUsuarioIdActual();
            if (string.IsNullOrEmpty(usuarioActual))
                return Unauthorized();

            var esAdmin = User.IsInRole("Administrador");
            if (!esAdmin && !string.Equals(usuarioActual, usuarioId, StringComparison.Ordinal))
            {
                return Forbid();
            }

            var perfil = await _db.Perfiles.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);
            if (perfil == null)
                return NotFound(new { mensaje = "Perfil no encontrado." });

            return Ok(perfil);
        }

        [Authorize(Roles = "Administrador")]
        [HttpGet]
        public async Task<IActionResult> ListarTodos()
        {
            var perfiles = await _db.Perfiles
                .OrderBy(p => p.NombreCompleto)
                .ToListAsync();

            return Ok(perfiles);
        }

        private async Task NotificarCambioPerfilAsync(Perfil perfil)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("NotificacionesApi");
                var payload = new NotificarCorreoDto
                {
                    UsuarioId = perfil.UsuarioId,
                    Destinatario = perfil.Correo,
                    Tipo = "CambioPerfil",
                    Asunto = "Actualización de datos de perfil",
                    CuerpoHtml = $"<p>Hola {System.Net.WebUtility.HtmlEncode(perfil.NombreCompleto)},</p><p>Te informamos que los datos de tu perfil fueron actualizados recientemente.</p>"
                };

                var response = await client.PostAsJsonAsync("api/notificaciones/enviar", payload);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Notificaciones.Api devolvió estado {StatusCode} al notificar cambio de perfil.", response.StatusCode);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo notificar la actualización de perfil a Notificaciones.Api.");
            }
        }
    }
}
