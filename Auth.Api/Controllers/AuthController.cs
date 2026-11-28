using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Auth.Api.DTOs;
using Auth.Api.Models;
using Auth.Api.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Auth.Api.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly JwtService _jwtService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _config;
        private readonly ILogger<AuthController> _logger;
        private readonly IWebHostEnvironment _env;

        public AuthController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            JwtService jwtService,
            IHttpClientFactory httpClientFactory,
            IConfiguration config,
            ILogger<AuthController> logger,
            IWebHostEnvironment env)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _jwtService = jwtService;
            _httpClientFactory = httpClientFactory;
            _config = config;
            _logger = logger;
            _env = env;
        }

        [HttpPost("registro")]
        public async Task<IActionResult> Registro([FromBody] RegistroRequest request)
        {
            var correoNormalizado = request.Correo.Trim().ToLowerInvariant();
            var existente = await _userManager.FindByEmailAsync(correoNormalizado);
            if (existente != null)
            {
                return Conflict(new { mensaje = "El correo ya se encuentra registrado." });
            }

            var usuario = new ApplicationUser
            {
                UserName = correoNormalizado,
                Email = correoNormalizado,
                NombreCompleto = request.NombreCompleto.Trim(),
                EmailConfirmed = true,
                Activo = true,
                FechaRegistroUtc = DateTime.UtcNow
            };

            var resultado = await _userManager.CreateAsync(usuario, request.Contrasena);
            if (!resultado.Succeeded)
            {
                return BadRequest(new
                {
                    mensaje = "No se pudo completar el registro.",
                    errores = resultado.Errors.Select(e => e.Description)
                });
            }

            await _userManager.AddToRoleAsync(usuario, "Cliente");

            var (perfilCreado, statusCodeError, mensajeError) = await CrearPerfilEnUsuariosApiAsync(
                usuario.Id, usuario.NombreCompleto, correoNormalizado, request.Telefono, request.Direccion);

            if (!perfilCreado)
            {
                // Compensacion para no dejar una cuenta activa sin perfil en UsuariosDB
                await _userManager.DeleteAsync(usuario);
                return StatusCode(statusCodeError, new { mensaje = mensajeError });
            }

            var cuerpoBienvenida = "<p>¡Hola! Gracias por usar este sistema.</p>" +
                                   "<p>Tu cuenta ha sido creada con éxito.</p>";
            var (correoEnviado, _, _) = await EnviarCorreoNotificacionesApiAsync(
                usuario.Id, correoNormalizado, "Bienvenida", "Bienvenido al sistema", cuerpoBienvenida);

            return Created(string.Empty, new
            {
                mensaje = "Usuario registrado correctamente.",
                usuarioId = usuario.Id,
                correo = usuario.Email,
                rol = "Cliente",
                correoBienvenidaEnviado = correoEnviado
            });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            var correoNormalizado = request.Correo.Trim().ToLowerInvariant();
            var usuario = await _userManager.FindByEmailAsync(correoNormalizado);
            if (usuario == null)
            {
                return Unauthorized(new { mensaje = "Credenciales inválidas." });
            }

            if (!usuario.Activo)
            {
                return StatusCode(403, new { mensaje = "La cuenta se encuentra deshabilitada." });
            }

            var resultado = await _signInManager.CheckPasswordSignInAsync(
                usuario, request.Contrasena, lockoutOnFailure: true);

            if (resultado.IsLockedOut)
            {
                return StatusCode(423, new { mensaje = "Cuenta bloqueada temporalmente por múltiples intentos fallidos." });
            }

            if (!resultado.Succeeded)
            {
                return Unauthorized(new { mensaje = "Credenciales inválidas." });
            }

            var roles = await _userManager.GetRolesAsync(usuario);
            var (token, expiraUtc) = _jwtService.GenerarToken(usuario, roles);

            return Ok(new
            {
                token,
                expiraUtc,
                usuarioId = usuario.Id,
                correo = usuario.Email,
                nombreCompleto = usuario.NombreCompleto,
                roles
            });
        }

        [HttpGet("google-login")]
        public IActionResult GoogleLogin()
        {
            var redirectUrl = Url.Action(nameof(GoogleCallback), "Auth");
            var properties = new AuthenticationProperties { RedirectUri = redirectUrl };
            return Challenge(properties, GoogleDefaults.AuthenticationScheme);
        }

        [HttpGet("google-callback")]
        public async Task<IActionResult> GoogleCallback()
        {
            var authResult = await HttpContext.AuthenticateAsync(IdentityConstants.ExternalScheme);
            if (!authResult.Succeeded || authResult.Principal == null)
            {
                return Redirect("/index.html?error=google_autenticacion_fallida");
            }

            var sub = authResult.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
            var email = authResult.Principal.FindFirstValue(ClaimTypes.Email);
            var nombre = authResult.Principal.FindFirstValue(ClaimTypes.Name) ?? email;
            var emailVerifiedClaim = authResult.Principal.FindFirstValue("email_verified");

            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            if (string.IsNullOrWhiteSpace(sub) || string.IsNullOrWhiteSpace(email))
            {
                return Redirect("/index.html?error=google_datos_incompletos");
            }

            if (emailVerifiedClaim != null && !string.Equals(emailVerifiedClaim, "true", StringComparison.OrdinalIgnoreCase))
            {
                return Redirect("/index.html?error=google_correo_no_verificado");
            }

            var (ok, token, _, error) = await ProcesarUsuarioGoogleAsync(sub, email, nombre ?? email);
            if (!ok)
            {
                return Redirect($"/index.html?error={Uri.EscapeDataString(error ?? "google_error")}");
            }

            return Redirect($"/index.html#token={Uri.EscapeDataString(token!)}");
        }

        [HttpPost("google-validar-externo")]
        public async Task<IActionResult> GoogleValidarExterno([FromBody] GoogleTokenRequest request)
        {
            var clientIdEsperado = _config["Authentication:Google:ClientId"];
            if (string.IsNullOrWhiteSpace(clientIdEsperado))
            {
                return StatusCode(500, new { mensaje = "Autenticación con Google no configurada en el servidor." });
            }

            try
            {
                var client = _httpClientFactory.CreateClient("GoogleTokenInfo");
                var resp = await client.GetAsync($"tokeninfo?id_token={Uri.EscapeDataString(request.IdToken)}");
                if (!resp.IsSuccessStatusCode)
                {
                    return Unauthorized(new { mensaje = "Token de Google inválido o expirado." });
                }

                var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
                var aud = json.TryGetProperty("aud", out var audProp) ? audProp.GetString() : null;
                var iss = json.TryGetProperty("iss", out var issProp) ? issProp.GetString() : null;
                var sub = json.TryGetProperty("sub", out var subProp) ? subProp.GetString() : null;
                var email = json.TryGetProperty("email", out var emailProp) ? emailProp.GetString() : null;
                var emailVerified = json.TryGetProperty("email_verified", out var evProp) ? evProp.GetString() : null;
                var name = json.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : email;

                var issValido = iss is "accounts.google.com" or "https://accounts.google.com";
                if (!issValido ||
                    !string.Equals(aud, clientIdEsperado, StringComparison.Ordinal) ||
                    !string.Equals(emailVerified, "true", StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrWhiteSpace(sub) ||
                    string.IsNullOrWhiteSpace(email))
                {
                    return Unauthorized(new { mensaje = "El token de Google no superó las validaciones de seguridad." });
                }

                var (ok, token, expiraUtc, error) = await ProcesarUsuarioGoogleAsync(sub, email, name ?? email);
                if (!ok)
                {
                    return Unauthorized(new { mensaje = error });
                }

                return Ok(new { token, expiraUtc, rol = "Cliente" });
            }
            catch (TaskCanceledException)
            {
                return StatusCode(408, new { mensaje = "Tiempo de espera agotado al validar el token con Google." });
            }
            catch (HttpRequestException)
            {
                return StatusCode(503, new { mensaje = "No se pudo conectar con el servicio de validación de Google." });
            }
        }

        [HttpPost("recuperar-contrasena")]
        public async Task<IActionResult> RecuperarContrasena([FromBody] RecuperarContrasenaRequest request)
        {
            const string respuestaGenerica = "Si el correo está registrado y activo, recibirás un enlace para restablecer tu contraseña.";

            var correoNormalizado = request.Correo.Trim().ToLowerInvariant();
            var usuario = await _userManager.FindByEmailAsync(correoNormalizado);

            if (usuario == null || !usuario.Activo)
            {
                return Ok(new { mensaje = respuestaGenerica });
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(usuario);
            var tokenCodificado = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var enlace = $"{baseUrl}/index.html?correo={Uri.EscapeDataString(correoNormalizado)}&token={Uri.EscapeDataString(tokenCodificado)}";

            var cuerpoHtml = "<p>¡Hola! Gracias por usar este sistema.</p>" +
                             "<p>Recibimos una solicitud para restablecer tu contraseña. Haz clic en el siguiente enlace:</p>" +
                             $"<p><a href=\"{enlace}\">Restablecer contraseña</a></p>" +
                             "<p>Si no solicitaste este cambio, ignora este mensaje.</p>";

            var (enviado, statusCodeError, mensajeError) = await EnviarCorreoNotificacionesApiAsync(
                usuario.Id, correoNormalizado, "Recuperacion", "Recuperación de contraseña", cuerpoHtml);

            if (!enviado)
            {
                return StatusCode(statusCodeError, new { mensaje = mensajeError });
            }

            return Ok(new { mensaje = respuestaGenerica });
        }

        [HttpPost("restablecer-contrasena")]
        public async Task<IActionResult> RestablecerContrasena([FromBody] RestablecerContrasenaRequest request)
        {
            var correoNormalizado = request.Correo.Trim().ToLowerInvariant();
            var usuario = await _userManager.FindByEmailAsync(correoNormalizado);
            if (usuario == null || !usuario.Activo)
            {
                return BadRequest(new { mensaje = "No se pudo restablecer la contraseña." });
            }

            string tokenDecodificado;
            try
            {
                var bytes = WebEncoders.Base64UrlDecode(request.Token);
                tokenDecodificado = Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                return BadRequest(new { mensaje = "El token de recuperación tiene un formato inválido." });
            }

            var resultado = await _userManager.ResetPasswordAsync(usuario, tokenDecodificado, request.NuevaContrasena);
            if (!resultado.Succeeded)
            {
                return BadRequest(new
                {
                    mensaje = "El token es inválido, expiró o ya fue utilizado.",
                    errores = resultado.Errors.Select(e => e.Description)
                });
            }

            await _userManager.UpdateSecurityStampAsync(usuario);

            return Ok(new { mensaje = "Contraseña restablecida correctamente." });
        }

        [Authorize]
        [HttpPost("cambiar-contrasena")]
        public async Task<IActionResult> CambiarContrasena([FromBody] CambiarContrasenaRequest request)
        {
            var usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (string.IsNullOrEmpty(usuarioId))
                return Unauthorized();

            var usuario = await _userManager.FindByIdAsync(usuarioId);
            if (usuario == null)
                return Unauthorized();

            var resultado = await _userManager.ChangePasswordAsync(
                usuario, request.ContrasenaActual, request.NuevaContrasena);

            if (!resultado.Succeeded)
            {
                return BadRequest(new
                {
                    mensaje = "No se pudo cambiar la contraseña. Verifica tu contraseña actual.",
                    errores = resultado.Errors.Select(e => e.Description)
                });
            }

            return Ok(new { mensaje = "Contraseña actualizada correctamente." });
        }

        private async Task<(bool Ok, string? Token, DateTime ExpiraUtc, string? Error)> ProcesarUsuarioGoogleAsync(
            string sub, string email, string nombre)
        {
            var correoNormalizado = email.Trim().ToLowerInvariant();
            var usuario = await _userManager.FindByLoginAsync("Google", sub);

            if (usuario == null)
            {
                var usuarioPorCorreo = await _userManager.FindByEmailAsync(correoNormalizado);
                if (usuarioPorCorreo != null)
                {
                    return (false, null, default, "Ya existe una cuenta local con ese correo. No se vincula automáticamente por seguridad.");
                }

                usuario = new ApplicationUser
                {
                    UserName = correoNormalizado,
                    Email = correoNormalizado,
                    NombreCompleto = nombre.Trim(),
                    EmailConfirmed = true,
                    Activo = true,
                    FechaRegistroUtc = DateTime.UtcNow
                };

                var crearResultado = await _userManager.CreateAsync(usuario);
                if (!crearResultado.Succeeded)
                {
                    return (false, null, default, "No se pudo registrar el usuario externo.");
                }

                await _userManager.AddLoginAsync(usuario, new UserLoginInfo("Google", sub, "Google"));
                await _userManager.AddToRoleAsync(usuario, "Cliente");

                var (perfilCreado, _, errorPerfil) = await CrearPerfilEnUsuariosApiAsync(
                    usuario.Id, usuario.NombreCompleto, correoNormalizado, null, null);

                if (!perfilCreado)
                {
                    await _userManager.DeleteAsync(usuario);
                    return (false, null, default, errorPerfil ?? "No se pudo crear el perfil en Usuarios.Api.");
                }
            }

            if (!usuario.Activo)
            {
                return (false, null, default, "La cuenta se encuentra deshabilitada.");
            }

            if (await _userManager.IsLockedOutAsync(usuario))
            {
                return (false, null, default, "La cuenta se encuentra bloqueada temporalmente.");
            }

            var roles = await _userManager.GetRolesAsync(usuario);
            var (jwt, expiraUtc) = _jwtService.GenerarToken(usuario, roles);
            return (true, jwt, expiraUtc, null);
        }

        private async Task<(bool Exito, int StatusCode, string Mensaje)> CrearPerfilEnUsuariosApiAsync(
            string usuarioId, string nombreCompleto, string correo, string? telefono, string? direccion)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("UsuariosApi");
                var reqMessage = new HttpRequestMessage(HttpMethod.Post, "api/perfiles/interno")
                {
                    Content = JsonContent.Create(new CrearPerfilInternoDto
                    {
                        UsuarioId = usuarioId,
                        NombreCompleto = nombreCompleto,
                        Correo = correo,
                        Telefono = telefono,
                        Direccion = direccion
                    })
                };

                if (_env.IsDevelopment() && Request.Headers.TryGetValue("X-Simulate-Delay-Ms", out var delayVal))
                {
                    reqMessage.Headers.TryAddWithoutValidation("X-Simulate-Delay-Ms", delayVal.ToString());
                }

                var response = await client.SendAsync(reqMessage);
                if (response.IsSuccessStatusCode)
                {
                    return (true, 200, string.Empty);
                }

                _logger.LogWarning("Usuarios.Api respondió {StatusCode} durante el registro.", response.StatusCode);
                return (false, 503, "No se pudo crear el perfil en Usuarios.Api; el registro fue revertido.");
            }
            catch (TaskCanceledException)
            {
                _logger.LogWarning("Timeout de HttpClient al comunicarse con Usuarios.Api durante el registro.");
                return (false, 408, "Tiempo de espera agotado al comunicarse con Usuarios.Api; el registro fue revertido.");
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Error de conexión al comunicarse con Usuarios.Api.");
                return (false, 503, "Usuarios.Api no está disponible en este momento; el registro fue revertido.");
            }
        }

        private async Task<(bool Exito, int StatusCode, string Mensaje)> EnviarCorreoNotificacionesApiAsync(
            string usuarioId, string destinatario, string tipo, string asunto, string cuerpoHtml)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("NotificacionesApi");
                var reqMessage = new HttpRequestMessage(HttpMethod.Post, "api/notificaciones/enviar")
                {
                    Content = JsonContent.Create(new EnviarCorreoInternoDto
                    {
                        UsuarioId = usuarioId,
                        Destinatario = destinatario,
                        Tipo = tipo,
                        Asunto = asunto,
                        CuerpoHtml = cuerpoHtml
                    })
                };

                if (_env.IsDevelopment() && Request.Headers.TryGetValue("X-Simulate-Delay-Ms", out var delayVal))
                {
                    reqMessage.Headers.TryAddWithoutValidation("X-Simulate-Delay-Ms", delayVal.ToString());
                }

                var response = await client.SendAsync(reqMessage);
                if (response.IsSuccessStatusCode)
                {
                    return (true, 200, string.Empty);
                }

                _logger.LogWarning("Notificaciones.Api respondió {StatusCode} para envío tipo {Tipo}.", response.StatusCode, tipo);
                return (false, 503, "El servicio de notificaciones no pudo enviar el correo. Intenta nuevamente más tarde.");
            }
            catch (TaskCanceledException)
            {
                _logger.LogWarning("Timeout de HttpClient al comunicarse con Notificaciones.Api para envío tipo {Tipo}.", tipo);
                return (false, 408, "Tiempo de espera agotado al contactar el servicio de notificaciones.");
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Notificaciones.Api no disponible para envío tipo {Tipo}.", tipo);
                return (false, 503, "El servicio de notificaciones no se encuentra disponible. Intenta nuevamente más tarde.");
            }
        }
    }
}
