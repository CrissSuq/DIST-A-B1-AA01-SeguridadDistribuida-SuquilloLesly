using Auth.Api.DTOs;
using Auth.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers
{
    [ApiController]
    [Route("api/admin")]
    [Authorize(Roles = "Administrador")]
    public class AdminController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public AdminController(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        [HttpGet("usuarios")]
        public async Task<IActionResult> ListarUsuarios()
        {
            var usuarios = await _userManager.Users
                .OrderBy(u => u.Email)
                .ToListAsync();

            var resultado = new List<object>();
            foreach (var u in usuarios)
            {
                var roles = await _userManager.GetRolesAsync(u);
                resultado.Add(new
                {
                    u.Id,
                    u.Email,
                    u.NombreCompleto,
                    u.Activo,
                    BloqueadoHastaUtc = u.LockoutEnd,
                    u.FechaRegistroUtc,
                    Roles = roles
                });
            }

            return Ok(resultado);
        }

        [HttpPut("usuarios/{id}/rol")]
        public async Task<IActionResult> CambiarRol(string id, [FromBody] CambiarRolRequest request)
        {
            if (request.Rol is not ("Cliente" or "Administrador"))
            {
                return BadRequest(new { mensaje = "Rol inválido. Solo se permite 'Cliente' o 'Administrador'." });
            }

            var usuario = await _userManager.FindByIdAsync(id);
            if (usuario == null)
            {
                return NotFound(new { mensaje = "Usuario no encontrado." });
            }

            var rolesActuales = await _userManager.GetRolesAsync(usuario);
            if (rolesActuales.Contains("Administrador") && request.Rol != "Administrador")
            {
                if (await EsUltimoAdminActivoAsync(usuario.Id))
                {
                    return BadRequest(new { mensaje = "No se puede quitar el rol al último Administrador activo del sistema." });
                }
            }

            if (rolesActuales.Count > 0)
            {
                await _userManager.RemoveFromRolesAsync(usuario, rolesActuales);
            }

            await _userManager.AddToRoleAsync(usuario, request.Rol);
            await _userManager.UpdateSecurityStampAsync(usuario);

            return Ok(new { mensaje = "Rol actualizado correctamente.", usuarioId = usuario.Id, rol = request.Rol });
        }

        [HttpPut("usuarios/{id}/estado")]
        public async Task<IActionResult> CambiarEstado(string id, [FromBody] CambiarEstadoRequest request)
        {
            var usuario = await _userManager.FindByIdAsync(id);
            if (usuario == null)
            {
                return NotFound(new { mensaje = "Usuario no encontrado." });
            }

            var roles = await _userManager.GetRolesAsync(usuario);
            if (!request.Activo && roles.Contains("Administrador"))
            {
                if (await EsUltimoAdminActivoAsync(usuario.Id))
                {
                    return BadRequest(new { mensaje = "No se puede deshabilitar al último Administrador activo del sistema." });
                }
            }

            usuario.Activo = request.Activo;
            await _userManager.UpdateAsync(usuario);

            if (!request.Activo)
            {
                await _userManager.UpdateSecurityStampAsync(usuario);
            }

            return Ok(new
            {
                mensaje = request.Activo ? "Cuenta habilitada." : "Cuenta deshabilitada.",
                usuarioId = usuario.Id,
                activo = usuario.Activo
            });
        }

        private async Task<bool> EsUltimoAdminActivoAsync(string usuarioId)
        {
            var admins = await _userManager.GetUsersInRoleAsync("Administrador");
            var adminsActivos = admins.Where(a => a.Activo).ToList();
            return adminsActivos.Count == 1 && adminsActivos[0].Id == usuarioId;
        }
    }
}
