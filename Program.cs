using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using qrs_back.Data;
using qrs_back.Endpoints;
using qrs_back.Puente;
using qrs_back.Seguridad;
using qrs_back.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDb>(o => o
    .UseSqlite(builder.Configuration.GetConnectionString("Qrs"))
    // Tallas y lotes dependen de Orden, que tiene filtro de borrado lógico. Es intencional: si la orden
    // está oculta, sus tallas también. EF lo advierte por si fuera un error; aquí no lo es.
    .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));

builder.Services.AddOpenApi();

// Quién puede abrir el panel (React) y llamar a la API: solo compus de la red de la oficina
// (192.168.x.x, 10.x.x.x…). El panel vive en el servidor local, nunca en internet.
// AllowCredentials: para que el navegador mande la cookie de la sesión.
builder.Services.AddCors(o => o.AddPolicy("panel", p => p
    .SetIsOriginAllowed(EsRedLocal)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

// Usuarios y sesiones (cookie). Ver Seguridad/Sesiones.cs
builder.Services.AddSesiones();

// Las cookies de sesión se firman con unas claves. Se guardan en disco para que, cuando IIS reinicie
// la app (actualización, reciclado), nadie pierda su sesión. Carpeta: appsettings → "CarpetaClaves"
// (en el servidor, fuera de la carpeta de la app; p. ej. C:\qrs\datos\claves).
var carpetaClaves = builder.Configuration["CarpetaClaves"] ?? Path.Combine(builder.Environment.ContentRootPath, "claves");
var proteccion = builder.Services.AddDataProtection()
    .SetApplicationName("qrs")
    .PersistKeysToFileSystem(new DirectoryInfo(carpetaClaves));
if (OperatingSystem.IsWindows()) proteccion.ProtectKeysWithDpapi(protectToLocalMachine: true);

// Sincronización con la página pública de los QR (el "puente" en IONOS).
// Se configura en appsettings.json → "Puente". Sin configurar, no hace nada.
builder.Services.Configure<OpcionesPuente>(builder.Configuration.GetSection("Puente"));
builder.Services.AddHttpClient("puente", c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddHostedService<SincronizadorPuente>();

// Página pública del proveedor: máximo 30 llamadas por minuto por IP,
// para que nadie pueda ponerse a probar enlaces al azar.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("publico", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// El panel (React ya compilado) vive en wwwroot junto con proveedor.html: un solo sitio sirve panel y API.
// index.html nunca se guarda en caché, para que al actualizar todos vean la versión nueva al recargar
// (los archivos de assets/ llevan un código en el nombre y esos sí se pueden guardar).
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = c =>
    {
        if (c.File.Name == "index.html") c.Context.Response.Headers.CacheControl = "no-cache";
    },
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // documento en /openapi/v1.json
}

app.UseCors("panel");
app.UseAuthentication();

// Toda la API del panel pide sesión. Quedan abiertas solo:
//   /api/t/...            página del proveedor (el QR)
//   /api/sesion/entrar    y /api/sesion/salir
//   /api/dev/...          solo existe en Development
app.Use(async (ctx, next) =>
{
    var ruta = ctx.Request.Path;
    var abierta = !ruta.StartsWithSegments("/api")
        || ruta.StartsWithSegments("/api/t")
        || ruta.StartsWithSegments("/api/sesion/entrar")
        || ruta.StartsWithSegments("/api/sesion/salir")
        || ruta.StartsWithSegments("/api/dev");
    if (!abierta && ctx.User.Identity?.IsAuthenticated != true)
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await ctx.Response.WriteAsJsonAsync(new { error = "Tu sesión terminó. Vuelve a entrar." });
        return;
    }
    await next();
});

// Qué puede hacer cada rol (la pantalla esconde lo mismo, pero quien manda es esto):
//   admin, produccion → todo (usuarios: solo admin, ver UsuariosApi)
//   consulta          → solo ver (GET)
//   recepción         → ver y registrar entregas (sin precios: ver OrdenesApi)
app.Use(async (ctx, next) =>
{
    var ruta = ctx.Request.Path;
    if (ctx.User.Identity?.IsAuthenticated == true && ruta.StartsWithSegments("/api") && !ruta.StartsWithSegments("/api/sesion"))
    {
        var metodo = ctx.Request.Method;
        var soloVer = HttpMethods.IsGet(metodo) || HttpMethods.IsHead(metodo);
        var esEntrega = HttpMethods.IsPost(metodo) && EsRutaEntrega(ruta);
        string? negado =
            ctx.User.IsInRole(Roles.Consulta) && !soloVer ? "Tu usuario es de solo consulta."
            : (ctx.User.IsInRole(Roles.RecepcionProduccion) || ctx.User.IsInRole(Roles.RecepcionEmpaque)) && !soloVer && !esEntrega
                ? "Tu usuario solo puede registrar entregas."
            : null;
        if (negado is not null)
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { error = negado });
            return;
        }
    }
    await next();
});

app.UseAuthorization();
app.UseRateLimiter();

// Prueba de vida: si esto responde con las 4 empresas, la base y la migración están bien.
app.MapGet("/api/empresas", async (AppDb db) =>
    await db.Empresas
        .Where(e => e.Activo)
        .OrderBy(e => e.Nombre)
        .Select(e => new { e.Id, e.Nombre })
        .ToListAsync());

app.MapCatalogos();
app.MapProducciones();
app.MapOrdenes();
app.MapPublico();
app.MapUsuarios();
app.MapDev(); // solo existe con "dotnet run" (Development): /api/dev/sembrar

// Página del proveedor: el QR apunta aquí (en producción: https://pedidos.cartoonia.mx/t/{token}).
// Es un solo archivo en wwwroot; la página lee el token de la dirección y llama a /api/t/{token}.
var paginaProveedor = Path.Combine(builder.Environment.ContentRootPath, "wwwroot", "proveedor.html");
app.MapGet("/t/{token}", () => Results.File(paginaProveedor, "text/html; charset=utf-8"));

// Cualquier otra dirección que no sea de la API abre el panel (por si alguien guarda un enlace raro).
// Las de /api que no existen siguen dando 404.
app.MapFallback(async ctx =>
{
    var index = Path.Combine(app.Environment.WebRootPath ?? "", "index.html");
    if (ctx.Request.Path.StartsWithSegments("/api") || !File.Exists(index))
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    ctx.Response.ContentType = "text/html; charset=utf-8";
    ctx.Response.Headers.CacheControl = "no-cache";
    await ctx.Response.SendFileAsync(index);
});

// Al arrancar, la base se pone al día sola con las migraciones nuevas (así, en el servidor basta con publicar).
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<AppDb>().Database.MigrateAsync();

// Primera vez: crea el usuario admin (ver "AdminInicial" en appsettings.json)
await app.CrearAdminInicial();

app.Run();

// /api/ordenes/123/entrega
static bool EsRutaEntrega(PathString ruta)
{
    var partes = (ruta.Value ?? "").Trim('/').Split('/');
    return partes.Length == 4 && partes[0] == "api" && partes[1] == "ordenes" && int.TryParse(partes[2], out _) && partes[3] == "entrega";
}

static bool EsRedLocal(string origen)
{
    if (!Uri.TryCreate(origen, UriKind.Absolute, out var u)) return false;
    var h = u.Host;
    return h == "localhost" || h == "127.0.0.1" || h.StartsWith("192.168.") || h.StartsWith("10.")
        || (h.StartsWith("172.") && int.TryParse(h.Split('.')[1], out var b) && b >= 16 && b <= 31);
}