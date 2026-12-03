using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using qrs_back.Data;
using qrs_back.Entities;

namespace qrs_back.Seguridad;

public static class Sesiones
{
    public const string ClaimSello = "sello";
    public const string ClaimNombre = "nombre";

    public static IServiceCollection AddSesiones(this IServiceCollection services)
    {
        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(o =>
            {
                o.Cookie.Name = "qrs_sesion";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // en la red local es http
                o.ExpireTimeSpan = TimeSpan.FromHours(12);
                o.SlidingExpiration = true;
                o.Events.OnRedirectToLogin = c =>
                {
                    c.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                o.Events.OnRedirectToAccessDenied = c =>
                {
                    c.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return c.Response.WriteAsJsonAsync(new { error = "Tu usuario no tiene permiso para esto." });
                };
                o.Events.OnValidatePrincipal = async c =>
                {
                    var id = c.Principal?.IdUsuario();
                    var sello = c.Principal?.FindFirstValue(ClaimSello);
                    var db = c.HttpContext.RequestServices.GetRequiredService<AppDb>();
                    var vigente = id is int i && await db.Usuarios.AnyAsync(u => u.Id == i && u.Activo && u.Sello == sello);
                    if (!vigente)
                    {
                        c.RejectPrincipal();
                        await c.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        return;
                    }
                    var ahora = DateTime.UtcNow;
                    var hace2 = ahora.AddMinutes(-2);
                    await db.Usuarios
                        .Where(u => u.Id == id && (u.UltimaActividadEn == null || u.UltimaActividadEn < hace2))
                        .ExecuteUpdateAsync(x => x.SetProperty(u => u.UltimaActividadEn, (DateTime?)ahora));
                };
            });
        services.AddAuthorization();
        return services;
    }

    public static ClaimsPrincipal Principal(Usuario u) => new(new ClaimsIdentity(
        new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, u.Id.ToString()),
            new(ClaimTypes.Name, u.NombreUsuario),
            new(ClaimNombre, u.Nombre),
            new(ClaimTypes.Role, u.Rol),
            new(ClaimSello, u.Sello),
        },
        CookieAuthenticationDefaults.AuthenticationScheme));

    public static int? IdUsuario(this ClaimsPrincipal p) =>
        int.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public static async Task CrearAdminInicial(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var log = scope.ServiceProvider.GetRequiredService<ILogger<AppDb>>();
        try
        {
            if (await db.Usuarios.AnyAsync()) return;
            var usuario = app.Configuration["AdminInicial:Usuario"] ?? "admin";
            var contrasena = app.Configuration["AdminInicial:Contrasena"] ?? "admin";
            db.Usuarios.Add(new Usuario
            {
                NombreUsuario = usuario,
                Nombre = "Administrador",
                Rol = Roles.Admin,
                HuellaContrasena = Contrasenas.Huella(contrasena),
                DebeCambiarContrasena = true,
            });
            await db.SaveChangesAsync();
            log.LogWarning("Se creó el usuario inicial \"{Usuario}\". Entra y cambia su contraseña.", usuario);
        }
        catch (Exception e)
        {
            log.LogError("No se pudo revisar/crear el usuario inicial: {Error}", e.Message);
        }
    }
}