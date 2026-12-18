using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using qrs_back.Data;
using qrs_back.Entities;

namespace qrs_back.Endpoints;

/// <summary>Lo que regresa crear o editar (sin conteos).</summary>
public record CatalogoDto(int Id, string Nombre, bool Activo);

/// <summary>En la lista: usos = órdenes (proveedores, procesos) u OP (clientes) en las que aparece.</summary>
public record CatalogoListaDto(int Id, string Nombre, bool Activo, int Usos);

/// <summary>Cuerpo para crear o editar. En PUT, lo que venga null no se toca.</summary>
public record GuardarCatalogo(string? Nombre, bool? Activo);

/// <summary>
/// Proveedor con los procesos que hace (procesoIds) y, por proceso, su precio fijo opcional:
/// precios = { procesoId: centavos } (solo los que tienen precio).
/// </summary>
public record ProveedorDto(int Id, string Nombre, bool Activo, List<int> ProcesoIds, Dictionary<int, long> Precios, int Usos);

/// <summary>
/// Reemplaza la lista completa de procesos que hace. precios (solo admin) = { procesoId: centavos | null };
/// si no viene, los precios no se tocan. Un proceso que no venga en precios queda sin precio fijo.
/// </summary>
/// <summary>Proceso con el almacén (calendario) donde se recibe: "produccion", "empaque" o "ambos".</summary>
public record ProcesoDto(int Id, string Nombre, bool Activo, string Almacen, int Usos);

public record AlmacenDeProceso(string? Almacen);

public record ProcesosDeProveedor(List<int>? ProcesoIds, Dictionary<int, long?>? Precios);

/// <summary>Ajustes generales. null = no se ha cambiado: el panel usa el de fábrica.</summary>
public record AjustesDto(List<string>? Tallas, int? CapacidadProduccion, int? CapacidadEmpaque);

public static partial class CatalogosApi
{
    private const string ClaveTallas = "tallas";
    private const string ClaveCapProduccion = "capacidad.produccion";
    private const string ClaveCapEmpaque = "capacidad.empaque";

    public static void MapCatalogos(this IEndpointRouteBuilder app)
    {
        // Todo junto en una sola llamada al abrir el panel (y en cada actualización automática).
        // Incluye los ocultos para que las órdenes viejas sigan mostrando su nombre;
        // el front solo ofrece los activos en las listas para elegir.
        // Recepción no ve precios: a ellos les llegan los precios fijos de los proveedores vacíos.
        app.MapGet("/api/catalogos", async (ClaimsPrincipal yo, AppDb db) =>
        {
            var porCliente = await db.Producciones.GroupBy(p => p.ClienteId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
            var porProveedor = await db.Ordenes.GroupBy(o => o.ProveedorId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
            var porProceso = await db.Ordenes.GroupBy(o => o.ProcesoId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
            var proveedores = await Proveedores(db, porProveedor);
            if (OrdenesApi.SinPrecios(yo)) proveedores = proveedores.Select(p => p with { Precios = new Dictionary<int, long>() }).ToList();

            return new
            {
                empresas = await Lista(db.Empresas, new Dictionary<int, int>()),
                clientes = await Lista(db.Clientes, porCliente),
                proveedores,
                procesos = await Procesos(db, porProceso),
                ajustes = await LeerAjustes(db),
            };
        });

        // Las empresas no se editan desde aquí: son 4 fijas y vienen en la semilla.
        Mapear<Cliente>(app, "clientes", "cliente", db => db.Clientes, "OP",
            (db, id) => db.Producciones.IgnoreQueryFilters().CountAsync(p => p.ClienteId == id));
        Mapear<Proveedor>(app, "proveedores", "proveedor", db => db.Proveedores, "órdenes",
            (db, id) => db.Ordenes.IgnoreQueryFilters().CountAsync(o => o.ProveedorId == id));
        Mapear<Proceso>(app, "procesos", "proceso", db => db.Procesos, "órdenes",
            (db, id) => db.Ordenes.IgnoreQueryFilters().CountAsync(o => o.ProcesoId == id));

        // Qué procesos hace un proveedor y su precio fijo en cada uno (reemplaza la lista completa):
        //   { procesoIds: [2, 3], precios: { "2": 850, "3": 400 } }
        // Los precios solo los cambia el admin y no tocan ninguna orden ya hecha: solo llenan el precio de las nuevas.
        app.MapPut("/api/proveedores/{id:int}/procesos", async (int id, ProcesosDeProveedor cuerpo, ClaimsPrincipal yo, AppDb db) =>
        {
            var prov = await db.Proveedores.Include(p => p.Procesos).FirstOrDefaultAsync(p => p.Id == id);
            if (prov is null) return Results.NotFound();

            var ids = (cuerpo.ProcesoIds ?? []).Distinct().ToList();
            var existen = await db.Procesos.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToListAsync();
            if (existen.Count != ids.Count) return Resp.Mal("Alguno de esos procesos no existe.");
            if (cuerpo.Precios is not null)
            {
                if (!yo.IsInRole(Roles.Admin)) return Results.Json(new { error = "Solo el admin cambia los precios fijos." }, statusCode: StatusCodes.Status403Forbidden);
                if (cuerpo.Precios.Values.Any(v => v is < 0 or > 100_000_000)) return Resp.Mal("Escribe un precio válido.");
            }

            prov.Procesos.RemoveAll(x => !ids.Contains(x.ProcesoId));
            foreach (var pid in ids.Where(pid => prov.Procesos.All(x => x.ProcesoId != pid)))
                prov.Procesos.Add(new ProveedorProceso { ProveedorId = id, ProcesoId = pid });
            if (cuerpo.Precios is not null)
                foreach (var pp in prov.Procesos)
                    pp.PrecioCentavos = cuerpo.Precios.TryGetValue(pp.ProcesoId, out var precio) ? precio : null;

            await db.SaveChangesAsync();
            return Results.Ok(await UnProveedor(db, id));
        }).RequireAuthorization(p => p.RequireRole(Roles.Admin));

        // En qué calendario se recibe un proceso (solo admin): { almacen: "produccion" | "empaque" | "ambos" }.
        // Solo decide dónde se ven y se reciben sus entregas; no cambia nada más de las órdenes.
        app.MapPut("/api/procesos/{id:int}/almacen", async (int id, AlmacenDeProceso cuerpo, AppDb db) =>
        {
            var proc = await db.Procesos.FindAsync(id);
            if (proc is null) return Results.NotFound();
            if (!Almacenes.Valido(cuerpo.Almacen)) return Resp.Mal("Elige Producción, Empaque o Ambos.");

            proc.Almacen = cuerpo.Almacen;
            await db.SaveChangesAsync();
            var usos = await db.Ordenes.CountAsync(o => o.ProcesoId == id);
            return Results.Ok(new ProcesoDto(proc.Id, proc.Nombre, proc.Activo, OrdenesApi.AlmacenDe(proc.Nombre, proc.Almacen), usos));
        }).RequireAuthorization(p => p.RequireRole(Roles.Admin));

        // Ajustes generales (solo admin). Lo que venga null no se toca.
        // { tallas?: ["CH","M","G"], capacidadProduccion?: 3000, capacidadEmpaque?: 3000 }
        app.MapPut("/api/ajustes", async (AjustesDto cuerpo, AppDb db) =>
        {
            if (cuerpo.Tallas is not null)
            {
                var tallas = cuerpo.Tallas
                    .Select(t => Espacios().Replace(t ?? "", "").ToUpperInvariant())
                    .Where(t => t.Length > 0)
                    .Distinct()
                    .ToList();
                if (tallas.Count == 0) return Resp.Mal("Deja al menos una talla.");
                if (tallas.Count > 200) return Resp.Mal("Son demasiadas tallas (máximo 200).");
                if (tallas.FirstOrDefault(t => t.Length > 10) is string larga) return Resp.Mal($"La talla {larga} es muy larga (máximo 10).");
                await Poner(db, ClaveTallas, JsonSerializer.Serialize(tallas));
            }
            foreach (var (clave, valor) in new[] { (ClaveCapProduccion, cuerpo.CapacidadProduccion), (ClaveCapEmpaque, cuerpo.CapacidadEmpaque) })
            {
                if (valor is null) continue;
                if (valor is < 1 or > 1_000_000) return Resp.Mal("La capacidad debe ser de 1 a 1,000,000 piezas por día.");
                await Poner(db, clave, valor.Value.ToString());
            }
            await db.SaveChangesAsync();
            return Results.Ok(await LeerAjustes(db));
        }).RequireAuthorization(p => p.RequireRole(Roles.Admin));
    }

    private static async Task<List<ProveedorDto>> Proveedores(AppDb db, Dictionary<int, int> usos)
    {
        var lista = await db.Proveedores
            .OrderBy(x => x.Nombre)
            .Select(x => new { x.Id, x.Nombre, x.Activo, Procesos = x.Procesos.Select(pp => new { pp.ProcesoId, pp.PrecioCentavos }).ToList() })
            .ToListAsync();
        return lista.Select(x => new ProveedorDto(
            x.Id,
            x.Nombre,
            x.Activo,
            x.Procesos.Select(pp => pp.ProcesoId).Order().ToList(),
            x.Procesos.Where(pp => pp.PrecioCentavos != null).ToDictionary(pp => pp.ProcesoId, pp => pp.PrecioCentavos!.Value),
            usos.GetValueOrDefault(x.Id))).ToList();
    }

    private static async Task<List<ProcesoDto>> Procesos(AppDb db, Dictionary<int, int> usos)
    {
        var lista = await db.Procesos.OrderBy(x => x.Nombre).Select(x => new { x.Id, x.Nombre, x.Activo, x.Almacen }).ToListAsync();
        return lista.Select(x => new ProcesoDto(x.Id, x.Nombre, x.Activo, OrdenesApi.AlmacenDe(x.Nombre, x.Almacen), usos.GetValueOrDefault(x.Id))).ToList();
    }

    private static async Task<ProveedorDto> UnProveedor(AppDb db, int id)
    {
        var usos = await db.Ordenes.CountAsync(o => o.ProveedorId == id);
        return (await Proveedores(db, new Dictionary<int, int> { [id] = usos })).First(p => p.Id == id);
    }

    // GET    /api/{ruta}       lista
    // Escribir (alta, cambios, borrar) es solo del admin: así nadie da de alta "bordado" junto a "Bordado".
    // POST   /api/{ruta}       { nombre }            → 201, 400 si viene vacío, 409 si ya existe
    // PUT    /api/{ruta}/{id}  { nombre?, activo? }  → 200, 404, 409   (activo:false = ocultar)
    // DELETE /api/{ruta}/{id}  solo admin, solo si está oculto y nunca se usó (si no, se queda para el historial)
    private static void Mapear<T>(IEndpointRouteBuilder app, string ruta, string singular, Func<AppDb, DbSet<T>> tabla,
        string queCuenta, Func<AppDb, int, Task<int>> usosEnHistorial)
        where T : Catalogo, new()
    {
        var g = app.MapGroup($"/api/{ruta}");

        g.MapGet("/", (AppDb db) => Lista(tabla(db), new Dictionary<int, int>()));

        g.MapPost("/", async (GuardarCatalogo cuerpo, AppDb db) =>
        {
            var nombre = Limpiar(cuerpo.Nombre);
            if (nombre is null) return NombreInvalido();

            // La columna es NOCASE: "coppel" choca con "Coppel"
            if (await tabla(db).AnyAsync(x => x.Nombre == nombre))
                return Resp.Choca($"Ya existe el {singular} {nombre}.");

            var item = new T { Nombre = nombre, Activo = cuerpo.Activo ?? true };
            tabla(db).Add(item);
            await db.SaveChangesAsync();
            return Results.Created($"/api/{ruta}/{item.Id}", Dto(item));
        }).RequireAuthorization(p => p.RequireRole(Roles.Admin));

        g.MapPut("/{id:int}", async (int id, GuardarCatalogo cuerpo, AppDb db) =>
        {
            var item = await tabla(db).FindAsync(id);
            if (item is null) return Results.NotFound();

            if (cuerpo.Nombre is not null)
            {
                var nombre = Limpiar(cuerpo.Nombre);
                if (nombre is null) return NombreInvalido();
                if (await tabla(db).AnyAsync(x => x.Id != id && x.Nombre == nombre))
                    return Resp.Choca($"Ya existe el {singular} {nombre}.");
                item.Nombre = nombre;
            }
            if (cuerpo.Activo is bool activo) item.Activo = activo;

            await db.SaveChangesAsync();
            return Results.Ok(Dto(item));
        }).RequireAuthorization(p => p.RequireRole(Roles.Admin));

        // Borrar de verdad solo lo que nunca se usó (capturado por error). Lo usado se queda oculto
        // para que el historial siga mostrando su nombre. Cuentan también las órdenes borradas.
        g.MapDelete("/{id:int}", async (int id, AppDb db) =>
        {
            var item = await tabla(db).FindAsync(id);
            if (item is null) return Results.NotFound();
            if (item.Activo) return Resp.Choca("Primero ocúltalo.");

            var n = await usosEnHistorial(db, id);
            if (n > 0) return Resp.Choca($"Aparece en {n} {queCuenta} del historial: se queda oculto para no perderlo.");

            tabla(db).Remove(item); // sus procesos (si es proveedor) se borran con él
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole(Roles.Admin));
    }

    private static async Task<List<CatalogoListaDto>> Lista<T>(IQueryable<T> q, Dictionary<int, int> usos) where T : Catalogo
    {
        var lista = await q.OrderBy(x => x.Nombre).Select(x => new { x.Id, x.Nombre, x.Activo }).ToListAsync();
        return lista.Select(x => new CatalogoListaDto(x.Id, x.Nombre, x.Activo, usos.GetValueOrDefault(x.Id))).ToList();
    }

    private static CatalogoDto Dto(Catalogo x) => new(x.Id, x.Nombre, x.Activo);

    private static IResult NombreInvalido() => Resp.Mal("Escribe un nombre de hasta 80 caracteres.");

    /// <summary>Quita espacios de más ("  Palacio   de Hierro " → "Palacio de Hierro"). Null si queda vacío o muy largo.</summary>
    private static string? Limpiar(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var n = Espacios().Replace(s.Trim(), " ");
        return n.Length <= 80 ? n : null;
    }

    // ---------- Ajustes ----------
    private static async Task<AjustesDto> LeerAjustes(AppDb db)
    {
        var d = await db.Ajustes.ToDictionaryAsync(a => a.Clave, a => a.Valor);
        List<string>? tallas = null;
        if (d.TryGetValue(ClaveTallas, out var json))
        {
            try { tallas = JsonSerializer.Deserialize<List<string>>(json); }
            catch (JsonException) { /* valor dañado: se usan las de fábrica */ }
        }
        return new AjustesDto(tallas, Entero(d, ClaveCapProduccion), Entero(d, ClaveCapEmpaque));
    }

    private static int? Entero(Dictionary<string, string> d, string clave) =>
        d.TryGetValue(clave, out var v) && int.TryParse(v, out var n) ? n : null;

    private static async Task Poner(AppDb db, string clave, string valor)
    {
        var a = await db.Ajustes.FindAsync(clave);
        if (a is null) db.Ajustes.Add(new Ajuste { Clave = clave, Valor = valor });
        else a.Valor = valor;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacios();
}