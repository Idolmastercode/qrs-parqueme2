using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using qrs_back.Data;
using qrs_back.Entities;
using qrs_back.Seguridad;

namespace qrs_back.Endpoints;

public record SesionOut(int Id, string Usuario, string Nombre, string Rol, bool DebeCambiarContrasena);
public record EntrarIn(string? Usuario, string? Contrasena);
public record CambiarContrasenaIn(string? Actual, string? Nueva);
public record UsuarioOut(int Id, string Usuario, string Nombre, string Rol, bool Activo, bool DebeCambiarContrasena,
    DateTime? UltimoAccesoEn, DateTime? UltimaActividadEn, DateTime CreadoEn);
public record UsuarioNuevo(string? Usuario, string? Nombre, string? Rol, string? Contrasena);
public record UsuarioCambios(string? Usuario, string? Contrasena, string? Nombre, string? Rol, bool? Activo);
public record ResetContrasenaIn(string? Contrasena);

/// <summary>
/// SESIÓN (cualquiera):
///   POST /api/sesion/entrar      { usuario, contrasena }  → abre la sesión (cookie)
///   POST /api/sesion/salir
///   GET  /api/sesion             quién soy (401 si no hay sesión)
///   POST /api/sesion/contrasena  { actual, nueva }        → cambiar la mía
/// USUARIOS (solo admin):
///   GET  /api/usuarios
///   POST /api/usuarios                     { usuario, contrasena, rol, nombre? }  (sin nombre: el usuario)
///   PUT  /api/usuarios/{id}                { usuario?, contrasena?, rol?, activo?, nombre? }  el admin cambia lo que sea
///   POST /api/usuarios/{id}/contrasena     { contrasena }
///   POST /api/usuarios/{id}/cerrar-sesiones          → lo saca de todas las compus donde esté
///   DELETE /api/usuarios/{id}                        → solo si ya está desactivado (primero se desactiva)
/// Nunca puede quedarse el sistema sin un admin activo, y nadie se desactiva o se borra a sí mismo.
/// </summary>
public static partial class UsuariosApi
{
    public static void MapUsuarios(this IEndpointRouteBuilder app)
    {
        // ---------- Sesión ----------
        var s = app.MapGroup("/api/sesion");

        s.MapPost("/entrar", async (EntrarIn c, AppDb db, HttpContext http) =>
        {
            var nombre = (c.Usuario ?? "").Trim();
            var u = nombre == "" ? null : await db.Usuarios.FirstOrDefaultAsync(x => x.NombreUsuario == nombre);
            // Mismo mensaje si no existe o si la contraseña está mal (no se revela cuál)
            if (u is null || !u.Activo || !Contrasenas.Verificar(c.Contrasena ?? "", u.HuellaContrasena))
                return Results.Json(new { error = "Usuario o contraseña incorrectos." }, statusCode: StatusCodes.Status401Unauthorized);

            u.UltimoAccesoEn = DateTime.UtcNow;
            await db.SaveChangesAsync();
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, Sesiones.Principal(u));
            return Results.Ok(Sesion(u));
        }).RequireRateLimiting("publico"); // 30 intentos por minuto por compu

        s.MapPost("/salir", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        s.MapGet("/", async (ClaimsPrincipal yo, AppDb db) =>
        {
            var u = await Yo(yo, db);
            return u is null ? Results.Unauthorized() : Results.Ok(Sesion(u));
        }).RequireAuthorization();

        s.MapPost("/contrasena", async (CambiarContrasenaIn c, ClaimsPrincipal yo, AppDb db, HttpContext http) =>
        {
            var u = await Yo(yo, db);
            if (u is null) return Results.Unauthorized();
            if (!Contrasenas.Verificar(c.Actual ?? "", u.HuellaContrasena)) return Resp.Mal("La contraseña actual no es correcta.");
            if (Contrasenas.Revisar(c.Nueva) is string e) return Resp.Mal(e);
            u.HuellaContrasena = Contrasenas.Huella(c.Nueva!);
            u.DebeCambiarContrasena = false;
            u.Sello = NuevoSello(); // cierra sus otras sesiones…
            await db.SaveChangesAsync();
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, Sesiones.Principal(u)); // …pero no esta
            return Results.Ok(Sesion(u));
        }).RequireAuthorization();

        // ---------- Usuarios (admin) ----------
        var g = app.MapGroup("/api/usuarios").RequireAuthorization(p => p.RequireRole(Roles.Admin));

        g.MapGet("/", async (AppDb db) =>
            (await db.Usuarios.OrderBy(x => x.Nombre).ToListAsync()).Select(Out));

        g.MapPost("/", async (UsuarioNuevo c, AppDb db) =>
        {
            var usuario = LimpiarUsuario(c.Usuario);
            if (usuario is null) return Resp.Mal("El usuario debe tener de 3 a 40 letras, números, punto, guion o guion bajo (sin espacios).");
            // Sencillo: si no ponen nombre, se muestra el usuario
            var nombre = string.IsNullOrWhiteSpace(c.Nombre) ? usuario : LimpiarNombre(c.Nombre);
            if (nombre is null) return Resp.Mal("El nombre puede tener hasta 80 caracteres.");
            if (!Roles.Todos.Contains(c.Rol)) return Resp.Mal("Ese rol no existe.");
            if (Contrasenas.Revisar(c.Contrasena) is string e) return Resp.Mal(e);
            if (await db.Usuarios.AnyAsync(x => x.NombreUsuario == usuario)) return Resp.Choca($"Ya existe el usuario {usuario}.");

            var u = new Usuario
            {
                NombreUsuario = usuario,
                Nombre = nombre,
                Rol = c.Rol!,
                HuellaContrasena = Contrasenas.Huella(c.Contrasena!),
                DebeCambiarContrasena = false, // la contraseña la pone el admin y ya
            };
            db.Usuarios.Add(u);
            await db.SaveChangesAsync();
            return Results.Ok(Out(u));
        });

        g.MapPut("/{id:int}", async (int id, UsuarioCambios c, AppDb db, ClaimsPrincipal yo) =>
        {
            var u = await db.Usuarios.FindAsync(id);
            if (u is null) return Results.NotFound();
            if (c.Activo == false && yo.IdUsuario() == id) return Resp.Choca("No puedes desactivarte a ti mismo.");

            if (c.Usuario is not null)
            {
                var usuario = LimpiarUsuario(c.Usuario);
                if (usuario is null) return Resp.Mal("El usuario debe tener de 3 a 40 letras, números, punto, guion o guion bajo (sin espacios).");
                if (await db.Usuarios.AnyAsync(x => x.Id != id && x.NombreUsuario == usuario)) return Resp.Choca($"Ya existe el usuario {usuario}.");
                // Si el nombre era el mismo usuario, se cambia junto
                if (u.Nombre == u.NombreUsuario && c.Nombre is null) u.Nombre = usuario;
                u.NombreUsuario = usuario;
            }
            if (c.Nombre is not null)
            {
                var nombre = LimpiarNombre(c.Nombre);
                if (nombre is null) return Resp.Mal("Escribe el nombre (hasta 80 caracteres).");
                u.Nombre = nombre;
            }
            if (!string.IsNullOrEmpty(c.Contrasena))
            {
                if (Contrasenas.Revisar(c.Contrasena) is string e) return Resp.Mal(e);
                u.HuellaContrasena = Contrasenas.Huella(c.Contrasena);
                u.DebeCambiarContrasena = false;
                u.Sello = NuevoSello(); // sus sesiones abiertas se cierran
            }
            var rol = c.Rol ?? u.Rol;
            var activo = c.Activo ?? u.Activo;
            if (!Roles.Todos.Contains(rol)) return Resp.Mal("Ese rol no existe.");
            // Nunca sin admin: si este era admin activo y deja de serlo, tiene que quedar otro
            var dejaDeSerAdmin = u.Rol == Roles.Admin && u.Activo && (rol != Roles.Admin || !activo);
            if (dejaDeSerAdmin && !await db.Usuarios.AnyAsync(x => x.Id != id && x.Rol == Roles.Admin && x.Activo))
                return Resp.Choca("Es el único admin activo. Primero da de alta otro admin.");

            if (rol != u.Rol || activo != u.Activo) u.Sello = NuevoSello(); // sus sesiones se cierran
            u.Rol = rol;
            u.Activo = activo;
            await db.SaveChangesAsync();
            return Results.Ok(Out(u));
        });

        g.MapPost("/{id:int}/cerrar-sesiones", async (int id, AppDb db, ClaimsPrincipal yo) =>
        {
            var u = await db.Usuarios.FindAsync(id);
            if (u is null) return Results.NotFound();
            if (yo.IdUsuario() == id) return Resp.Choca("Para cerrar tu propia sesión usa «Salir».");
            u.Sello = NuevoSello();
            u.UltimaActividadEn = null;
            await db.SaveChangesAsync();
            return Results.Ok(Out(u));
        });

        // Borrar para siempre: solo un usuario ya desactivado (lo que registró conserva su nombre como texto)
        g.MapDelete("/{id:int}", async (int id, AppDb db, ClaimsPrincipal yo) =>
        {
            var u = await db.Usuarios.FindAsync(id);
            if (u is null) return Results.NotFound();
            if (yo.IdUsuario() == id) return Resp.Choca("No puedes eliminarte a ti mismo.");
            if (u.Activo) return Resp.Choca("Primero desactívalo.");
            db.Usuarios.Remove(u);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        g.MapPost("/{id:int}/contrasena", async (int id, ResetContrasenaIn c, AppDb db) =>
        {
            var u = await db.Usuarios.FindAsync(id);
            if (u is null) return Results.NotFound();
            if (Contrasenas.Revisar(c.Contrasena) is string e) return Resp.Mal(e);
            u.HuellaContrasena = Contrasenas.Huella(c.Contrasena!);
            u.DebeCambiarContrasena = false;
            u.Sello = NuevoSello();
            await db.SaveChangesAsync();
            return Results.Ok(Out(u));
        });
    }

    private static async Task<Usuario?> Yo(ClaimsPrincipal p, AppDb db) =>
        p.IdUsuario() is int id ? await db.Usuarios.FirstOrDefaultAsync(x => x.Id == id && x.Activo) : null;

    private static SesionOut Sesion(Usuario u) => new(u.Id, u.NombreUsuario, u.Nombre, u.Rol, u.DebeCambiarContrasena);

    private static UsuarioOut Out(Usuario u) =>
        new(u.Id, u.NombreUsuario, u.Nombre, u.Rol, u.Activo, u.DebeCambiarContrasena, u.UltimoAccesoEn, u.UltimaActividadEn, u.CreadoEn);

    private static string NuevoSello() => Guid.NewGuid().ToString("N");

    private static string? LimpiarUsuario(string? s)
    {
        var n = (s ?? "").Trim().ToLowerInvariant();
        return UsuarioValido().IsMatch(n) ? n : null;
    }

    private static string? LimpiarNombre(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var n = Espacios().Replace(s.Trim(), " ");
        return n.Length <= 80 ? n : null;
    }

    [GeneratedRegex(@"^[a-z0-9._-]{3,40}$")]
    private static partial Regex UsuarioValido();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacios();
}