using Auth.Api.Models;
using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Data
{
    public static class SeedData
    {
        public static async Task InicializarAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SeedData");

            string[] roles = ["Cliente", "Administrador"];
            foreach (var rol in roles)
            {
                if (!await roleManager.RoleExistsAsync(rol))
                {
                    await roleManager.CreateAsync(new IdentityRole(rol));
                }
            }

            var adminEmail = config["SeedAdmin:Email"];
            var adminPassword = config["SeedAdmin:Password"];
            var adminNombre = config["SeedAdmin:NombreCompleto"] ?? "Administrador Inicial";

            if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
            {
                logger.LogInformation("SeedAdmin no configurado en secretos; se omite la creación automática del administrador inicial.");
                return;
            }

            var adminExistente = await userManager.FindByEmailAsync(adminEmail);
            if (adminExistente == null)
            {
                var admin = new ApplicationUser
                {
                    UserName = adminEmail.Trim().ToLowerInvariant(),
                    Email = adminEmail.Trim().ToLowerInvariant(),
                    NombreCompleto = adminNombre,
                    EmailConfirmed = true,
                    Activo = true
                };

                var resultado = await userManager.CreateAsync(admin, adminPassword);
                if (resultado.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, "Administrador");
                    logger.LogInformation("Administrador inicial creado correctamente.");
                }
                else
                {
                    logger.LogWarning("No se pudo crear el administrador inicial: {Errores}",
                        string.Join("; ", resultado.Errors.Select(e => e.Description)));
                }
            }
        }
    }
}
