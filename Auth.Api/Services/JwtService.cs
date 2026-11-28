using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Auth.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace Auth.Api.Services
{
    public class JwtService
    {
        private readonly IConfiguration _config;

        public JwtService(IConfiguration config)
        {
            _config = config;
        }

        public (string Token, DateTime ExpiraUtc) GenerarToken(ApplicationUser usuario, IList<string> roles)
        {
            var key = _config["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key no configurado.");
            var issuer = _config["Jwt:Issuer"] ?? "Auth.Api";
            var audience = _config["Jwt:Audience"] ?? "SistemaComercial.Apis";
            var minutos = int.TryParse(_config["Jwt:ExpirationMinutes"], out var m) ? m : 60;

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, usuario.Id),
                new(ClaimTypes.NameIdentifier, usuario.Id),
                new(JwtRegisteredClaimNames.Email, usuario.Email ?? string.Empty),
                new(ClaimTypes.Name, usuario.NombreCompleto),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            foreach (var rol in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, rol));
            }

            var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
            var creds = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
            var expiraUtc = DateTime.UtcNow.AddMinutes(minutos);

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: expiraUtc,
                signingCredentials: creds);

            return (new JwtSecurityTokenHandler().WriteToken(token), expiraUtc);
        }
    }
}
