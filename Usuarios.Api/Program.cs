using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Usuarios.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<UsuariosDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key no configurado en User Secrets o variables de entorno.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

var notifBaseUrl = builder.Configuration["Services:NotificacionesBaseUrl"] ?? "https://localhost:7003/";
var timeoutSeconds = int.TryParse(builder.Configuration["Services:TimeoutSeconds"], out var ts) ? ts : 8;
var serviceApiKey = builder.Configuration["ServiceAuth:ApiKey"] ?? string.Empty;

builder.Services.AddHttpClient("NotificacionesApi", client =>
{
    client.BaseAddress = new Uri(notifBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
    if (!string.IsNullOrWhiteSpace(serviceApiKey))
    {
        client.DefaultRequestHeaders.Add("X-Service-Key", serviceApiKey);
    }
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
