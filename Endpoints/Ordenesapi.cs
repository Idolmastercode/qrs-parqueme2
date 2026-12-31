using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using qrs_back.Data;
using qrs_back.Entities;
using qrs_back.Seguridad;

namespace qrs_back.Endpoints;

public record TallaDto(string Talla, int Pedidas, int Primeras, int Segundas);

public record LoteDto(int Cantidad, long PrecioCentavos, string? Talla, string? Motivo);

/// <summary>Misma forma que MOCK_ORDENES del front. Citas como "AAAA-MM-DDTHH:mm" (hora local).</summary>
public record OrdenOut(
    int Id, int ProduccionId, long Np, int ProcesoId, int ProveedorId,
    long PrecioCentavos, long PrecioSegundaCentavos, string Comentario,
    string? Token, DateTime? RecibidoEn, string? CitaPropuesta, string? CitaConfirmada,
    DateTime CreadoEn, List<TallaDto> Tallas, List<LoteDto> LotesSegundas,
    DateTime? EntregadaEn, string? RecibioNombre, string? NotaEntrega, List<TallaDto>? Declarado, int? Parte = null);

/// <summary>Nueva orden. Si la OP ya existe manda produccionId; si es nueva, manda nuevaProduccion.</summary>
public record OrdenNueva(
    int? ProduccionId, ProduccionIn? NuevaProduccion,
    long Np, int ProcesoId, int ProveedorId, long PrecioCentavos, long PrecioSegundaCentavos,
    List<TallaDto>? Tallas, string? Comentario, int? Parte = null);

/// <summary>Una parte al dividir: Id = orden que ya existe (la original o una parte anterior); sin Id = parte nueva.</summary>
public record ParteDivision(int? Id, int ProveedorId, long PrecioCentavos, long PrecioSegundaCentavos, List<TallaDto> Tallas);
public record Division(List<ParteDivision> Partes);

/// <summary>Cambios parciales: solo se toca lo que venga. Sirve para "Editar operación" y para guardar el conteo.
/// La parte (1234.1) va con la operación: si viene Np, la parte es la que venga (null = sin parte).</summary>
public record OrdenCambios(
    long? Np, int? ProcesoId, int? ProveedorId, long? PrecioCentavos, long? PrecioSegundaCentavos,
    List<TallaDto>? Tallas, string? Comentario, List<LoteDto>? LotesSegundas, int? Parte = null);

/// <summary>null o "" quita la cita (y el formulario del proveedor vuelve a abrirse).</summary>
public record CitaIn(string? CitaConfirmada);

/// <summary>Lo que de verdad llegó, por talla.</summary>
public record ConteoRecibido(string? Talla, int Primeras, int Segundas);

/// <summary>
/// Registrar la entrega: conteo real (los faltantes no se pagan) y nota. Todo menos el conteo es opcional.
/// Precios y lotes solo vienen desde el panel; desde el calendario (quien recibe) vienen en null y se conservan.
/// </summary>
public record EntregaIn(
    List<ConteoRecibido>? Tallas, long? PrecioCentavos, long? PrecioSegundaCentavos,
    List<LoteDto>? LotesSegundas, string? Recibio, string? Nota);

public record ReaperturaIn(string? Motivo, string? Quien);

/// <summary>
/// GET    /api/ordenes                lista con tallas y lotes
/// GET    /api/ordenes/{id}
/// POST   /api/ordenes                crear (y crear la OP si es nueva)  → { orden, produccion }
/// PATCH  /api/ordenes/{id}           editar datos y/o conteo
/// DELETE /api/ordenes/{id}           borrado lógico
/// POST   /api/ordenes/{id}/enlace    generar enlace QR (si ya tiene, regresa el mismo)
/// DELETE /api/ordenes/{id}/enlace    desactivar enlace
/// PUT    /api/ordenes/{id}/cita      { citaConfirmada }
/// POST   /api/ordenes/{id}/entrega          registrar lo que llegó (queda cerrada)
/// POST   /api/ordenes/{id}/reabrir-entrega  { motivo, quien }
/// POST   /api/ordenes/{id}/corregir-pedido  descarta la respuesta del proveedor para poder cambiar el pedido
/// POST   /api/ordenes/{id}/dividir          reparte la operación en partes (1234.0, 1234.1…) en un solo movimiento
///
/// Bloqueos:
///   - Con la entrega registrada no se edita, no se cambia la cita ni se borra (hay que reabrirla).
///   - Con respuesta del proveedor no se cambian tallas, pedidas, proceso ni proveedor (hay que corregir el pedido).
/// </summary>
public static class OrdenesApi
{
    public static void MapOrdenes(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/ordenes");

        g.MapGet("/", async (AppDb db, ClaimsPrincipal yo) =>
        {
            var lista = await ConDetalle(db).AsNoTracking().OrderBy(o => o.Id).ToListAsync();
            return lista.Select(o => Para(yo, Out(o))).ToList();
        });

        g.MapGet("/{id:int}", async (int id, AppDb db, ClaimsPrincipal yo) =>
            await ConDetalle(db).AsNoTracking().FirstOrDefaultAsync(o => o.Id == id) is Orden o
                ? Results.Ok(Para(yo, Out(o)))
                : Results.NotFound());

        // ---------- Crear ----------
        g.MapPost("/", async (OrdenNueva c, AppDb db) =>
        {
            Produccion? prod;
            var opNueva = false;

            if (c.ProduccionId is int pid)
            {
                prod = await db.Producciones.FirstOrDefaultAsync(p => p.Id == pid);
                if (prod is null) return Resp.Mal("Esa OP no existe.");
            }
            else if (c.NuevaProduccion is ProduccionIn nueva)
            {
                if (await ProduccionesApi.Revisar(db, nueva, null) is IResult e0) return e0;
                prod = new Produccion
                {
                    EmpresaId = nueva.EmpresaId,
                    Op = nueva.Op,
                    Modelo = ProduccionesApi.LimpiarModelo(nueva.Modelo),
                    ClienteId = nueva.ClienteId,
                };
                db.Producciones.Add(prod);
                opNueva = true;
            }
            else return Resp.Mal("Falta la OP.");

            var excepto = (int?)null;
            if (await RevisarCampos(db, prod.EmpresaId, prod.Id, c.Np, c.Parte, c.ProcesoId, c.ProveedorId, c.PrecioCentavos, c.PrecioSegundaCentavos, excepto) is IResult e1) return e1;

            var tallas = LimpiarTallas(c.Tallas);
            if (RevisarTallas(tallas) is string e2) return Resp.Mal(e2);
            if (RevisarComentario(c.Comentario) is string e3) return Resp.Mal(e3);

            var orden = new Orden
            {
                Produccion = prod,
                Np = c.Np,
                Parte = c.Parte,
                ProcesoId = c.ProcesoId,
                ProveedorId = c.ProveedorId,
                PrecioCentavos = c.PrecioCentavos,
                PrecioSegundaCentavos = c.PrecioSegundaCentavos,
                Comentario = LimpiarComentario(c.Comentario),
            };
            AplicarTallas(orden, tallas);
            db.Ordenes.Add(orden);
            await Aprender(db, orden.ProveedorId, orden.ProcesoId);
            await db.SaveChangesAsync();

            return Results.Created($"/api/ordenes/{orden.Id}", new
            {
                orden = Out(orden),
                produccion = opNueva ? ProduccionesApi.Out(prod) : null,
            });
        });

        // ---------- Editar (datos y/o conteo) ----------
        g.MapPatch("/{id:int}", async (int id, OrdenCambios c, AppDb db) =>
        {
            var o = await ConDetalle(db).FirstOrDefaultAsync(x => x.Id == id);
            if (o is null) return Results.NotFound();
            if (o.EntregadaEn is not null) return Resp.Choca("La entrega ya se registró. Para cambiar algo, reábrela.");
            // Lo que ve el proveedor no se cambia "por debajo" cuando ya respondió
            if (o.RecibidoEn is not null)
            {
                var cambiaPedido = (c.ProcesoId is int pr && pr != o.ProcesoId)
                    || (c.ProveedorId is int pv && pv != o.ProveedorId)
                    || (c.Tallas is not null && !MismoPedido(o, LimpiarTallas(c.Tallas)));
                if (cambiaPedido) return Resp.Choca("El proveedor ya respondió. Para cambiar cantidades, proceso o proveedor usa «Corregir pedido».");
            }
            var empresaId = await db.Producciones.Where(p => p.Id == o.ProduccionId).Select(p => p.EmpresaId).FirstAsync();

            var np = c.Np ?? o.Np;
            var parte = c.Np is null ? o.Parte : c.Parte;
            var procesoId = c.ProcesoId ?? o.ProcesoId;
            var proveedorId = c.ProveedorId ?? o.ProveedorId;
            var precio = c.PrecioCentavos ?? o.PrecioCentavos;
            var precioSegunda = c.PrecioSegundaCentavos ?? o.PrecioSegundaCentavos;
            if (await RevisarCampos(db, empresaId, o.ProduccionId, np, parte, procesoId, proveedorId, precio, precioSegunda, id) is IResult e1) return e1;

            // Lo que no venga se valida con lo que ya tiene: si bajan las segundas, los lotes viejos también deben cuadrar
            var tallas = c.Tallas is null
                ? o.Tallas.OrderBy(t => t.Posicion).Select(t => new TallaDto(t.Talla, t.Pedidas, t.Primeras, t.Segundas)).ToList()
                : LimpiarTallas(c.Tallas);
            if (RevisarTallas(tallas) is string e2) return Resp.Mal(e2);

            var lotes = c.LotesSegundas is null
                ? o.LotesSegundas.Select(l => new LoteDto(l.Cantidad, l.PrecioCentavos, l.Talla, l.Motivo)).ToList()
                : LimpiarLotes(c.LotesSegundas);
            if (RevisarLotes(lotes, tallas) is string e3) return Resp.Mal(e3);
            if (RevisarComentario(c.Comentario) is string e4) return Resp.Mal(e4);

            o.Np = np;
            o.Parte = parte;
            o.ProcesoId = procesoId;
            o.ProveedorId = proveedorId;
            o.PrecioCentavos = precio;
            o.PrecioSegundaCentavos = precioSegunda;
            if (c.Comentario is not null) o.Comentario = LimpiarComentario(c.Comentario);
            if (c.Tallas is not null) AplicarTallas(o, tallas);
            await Aprender(db, proveedorId, procesoId);
            if (c.LotesSegundas is not null)
            {
                o.LotesSegundas.Clear();
                o.LotesSegundas.AddRange(lotes.Select(l => new LoteSegundas
                {
                    Cantidad = l.Cantidad,
                    PrecioCentavos = l.PrecioCentavos,
                    Talla = l.Talla,
                    Motivo = l.Motivo,
                }));
            }

            await db.SaveChangesAsync();
            return Results.Ok(Out(o));
        });

        // ---------- Borrar ----------
        // ?eliminarOp=true → si era la última operación de su OP, también se borra la OP (no quedan OP vacías)
        g.MapDelete("/{id:int}", async (int id, bool? eliminarOp, AppDb db) =>
        {
            var o = await db.Ordenes.FirstOrDefaultAsync(x => x.Id == id);
            if (o is null) return Results.NotFound();
            if (o.EntregadaEn is not null) return Resp.Choca("No se puede eliminar: la entrega ya se registró.");
            o.EliminadoEn = DateTime.UtcNow;
            o.Token = null; // el enlace deja de funcionar

            if (eliminarOp == true && !await db.Ordenes.AnyAsync(x => x.ProduccionId == o.ProduccionId && x.Id != id))
            {
                var p = await db.Producciones.FirstOrDefaultAsync(x => x.Id == o.ProduccionId);
                if (p is not null) p.EliminadoEn = DateTime.UtcNow;
            }
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // ---------- Enlace QR ----------
        g.MapPost("/{id:int}/enlace", async (int id, AppDb db) =>
        {
            var o = await ConDetalle(db).FirstOrDefaultAsync(x => x.Id == id);
            if (o is null) return Results.NotFound();
            if (o.Token is null)
            {
                o.Token = await TokenLibre(db);
                o.TokenCreadoEn = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }
            return Results.Ok(Out(o));
        });

        g.MapDelete("/{id:int}/enlace", async (int id, AppDb db) =>
        {
            var o = await ConDetalle(db).FirstOrDefaultAsync(x => x.Id == id);
            if (o is null) return Results.NotFound();
            o.Token = null;
            o.TokenCreadoEn = null;
            await db.SaveChangesAsync();
            return Results.Ok(Out(o));
        });

        // ---------- Cita ----------
        g.MapPut("/{id:int}/cita", async (int id, CitaIn c, AppDb db) =>
        {
            var o = await ConDetalle(db).FirstOrDefaultAsync(x => x.Id == id);
            if (o is null) return Results.NotFound();
            if (o.EntregadaEn is not null) return Resp.Choca("La entrega ya se registró. Para cambiar la cita, reábrela.");

            if (string.IsNullOrWhiteSpace(c.CitaConfirmada)) o.CitaConfirmada = null;
            else if (LeerCita(c.CitaConfirmada) is DateTime f) o.CitaConfirmada = f;
            else return Resp.Mal("La cita debe venir como AAAA-MM-DDTHH:mm.");

            await db.SaveChangesAsync();
            return Results.Ok(Out(o));
        });

        // ---------- Registrar entrega: lo que de verdad llegó (y se paga) ----------
        g.MapPost("/{id:int}/entrega", async (int id, EntregaIn c, AppDb db, ClaimsPrincipal yo) =>
        {
            var o = await ConDetalle(db).FirstOrDefaultAsync(x => x.Id == id);
            if (o is null) return Results.NotFound();
            if (o.EntregadaEn is not null) return Resp.Choca("Esta entrega ya se registró.");

            // Recepción: solo entregas de su almacén, y sin tocar precios (aunque los manden)
            if (SinPrecios(yo))
            {
                var proceso = await db.Procesos.Where(p => p.Id == o.ProcesoId).Select(p => new { p.Nombre, p.Almacen }).FirstAsync();
                var almacen = AlmacenDe(proceso.Nombre, proceso.Almacen);
                var suyo = Almacenes.Llega(almacen, yo.IsInRole(Roles.RecepcionProduccion) ? Almacenes.Produccion : Almacenes.Empaque);
                if (!suyo) return Results.Json(new { error = "Esta entrega es del otro almacén." }, statusCode: StatusCodes.Status403Forbidden);
                c = c with { PrecioCentavos = null, PrecioSegundaCentavos = null, LotesSegundas = null };
            }
            // Si no escriben quién recibió, queda el usuario que la registró
            if (string.IsNullOrWhiteSpace(c.Recibio)) c = c with { Recibio = yo.FindFirstValue(Sesiones.ClaimNombre) };

            // Quién recibió: opcional
            var recibio = string.IsNullOrWhiteSpace(c.Recibio) ? null : c.Recibio.Trim();
            if (recibio is { Length: > 80 }) return Resp.Mal("El nombre de quien recibió puede tener hasta 80 caracteres.");
            var nota = string.IsNullOrWhiteSpace(c.Nota) ? null : c.Nota.Trim();
            if (nota is { Length: > 500 }) return Resp.Mal("La nota puede tener hasta 500 caracteres.");
            var precio = c.PrecioCentavos ?? o.PrecioCentavos;
            var precioSegunda = c.PrecioSegundaCentavos ?? o.PrecioSegundaCentavos;
            if (precio < 0 || precioSegunda < 0) return Resp.Mal("Los precios no pueden ser negativos.");

            // Conteo: exactamente las tallas de la orden
            var actuales = o.Tallas.OrderBy(t => t.Posicion).ToList();
            var conteo = c.Tallas ?? new List<ConteoRecibido>();
            foreach (var x in conteo)
                if (!actuales.Any(t => Igual(t.Talla, x.Talla))) return Resp.Mal($"La talla {x.Talla} no está en esta orden.");
            var recibidas = new List<TallaDto>();
            foreach (var t in actuales)
            {
                var x = conteo.FirstOrDefault(y => Igual(y.Talla, t.Talla));
                if (x is null) return Resp.Mal($"Falta lo recibido de la talla {t.Talla}.");
                if (x.Primeras < 0 || x.Segundas < 0) return Resp.Mal($"Talla {t.Talla}: no puede haber cantidades negativas.");
                recibidas.Add(new TallaDto(t.Talla, t.Pedidas, x.Primeras, x.Segundas));
            }
            // Sin lotes (se registró desde el calendario, sin precios): se quedan los que tenía, si todavía caben
            List<LoteDto> lotes;
            if (c.LotesSegundas is null)
            {
                lotes = o.LotesSegundas.Select(l => new LoteDto(l.Cantidad, l.PrecioCentavos, l.Talla, l.Motivo)).ToList();
                if (RevisarLotes(lotes, recibidas) is not null) lotes = [];
            }
            else
            {
                lotes = LimpiarLotes(c.LotesSegundas);
                if (RevisarLotes(lotes, recibidas) is string e1) return Resp.Mal(e1);
            }

            // Lo que había declarado el proveedor se guarda para comparar (si se reabre, se conserva el original)
            var declarado = actuales.Select(t => new TallaDto(t.Talla, t.Pedidas, t.Primeras, t.Segundas)).ToList();
            if (o.RecibidoEn is not null) o.DeclaradoJson ??= JsonSerializer.Serialize(declarado, Json);

            foreach (var t in actuales)
            {
                var r = recibidas.First(y => Igual(y.Talla, t.Talla));
                t.Primeras = r.Primeras;
                t.Segundas = r.Segundas;
            }
            o.PrecioCentavos = precio;
            o.PrecioSegundaCentavos = precioSegunda;
            o.LotesSegundas.Clear();
            o.LotesSegundas.AddRange(lotes.Select(l => new LoteSegundas { Cantidad = l.Cantidad, PrecioCentavos = l.PrecioCentavos, Talla = l.Talla, Motivo = l.Motivo }));
            o.EntregadaEn = DateTime.UtcNow;
            o.RecibioNombre = recibio;
            o.NotaEntrega = nota;

            db.CambiosOrden.Add(new CambioOrden
            {
                OrdenId = id,
                Accion = "entrega",
                Quien = recibio,
                Motivo = nota,
                Detalle = JsonSerializer.Serialize(new { declarado, recibido = recibidas, precio, precioSegunda, lotes }, Json),
                RegistradoEn = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
            return Results.Ok(Para(yo, Out(o)));
        });

        // ---------- Reabrir una entrega ya registrada (motivo opcional, queda en la bitácora) ----------
        g.MapPost("/{id:int}/reabrir-entrega", async (int id, ReaperturaIn c, AppDb db) =>
        {
            var o = await ConDetalle(db).FirstOrDefaultAsync(x => x.Id == id);
            if (o is null) return Results.NotFound();
            if (o.EntregadaEn is null) return Resp.Choca("Esta entrega no está registrada.");
            var motivo = string.IsNullOrWhiteSpace(c.Motivo) ? null : c.Motivo.Trim();
            if (motivo is { Length: > 500 }) return Resp.Mal("El motivo puede tener hasta 500 caracteres.");

            db.CambiosOrden.Add(new CambioOrden
            {
                OrdenId = id,
                Accion = "reapertura",
                Quien = string.IsNullOrWhiteSpace(c.Quien) ? null : c.Quien.Trim(),
                Motivo = motivo,
                Detalle = JsonSerializer.Serialize(new { recibio = o.RecibioNombre, entregadaEn = o.EntregadaEn, nota = o.NotaEntrega }, Json),
                RegistradoEn = DateTime.UtcNow,
            });
            o.EntregadaEn = null;
            o.RecibioNombre = null;
            o.NotaEntrega = null;
            await db.SaveChangesAsync();
            return Results.Ok(Out(o));
        });

        // ---------- Dividir: el mismo proceso de SAP repartido entre maquileros (1234.0, 1234.1, 1234.2…) ----------
        // Llegan todas las partes del grupo: las que ya existen se ajustan y las nuevas se crean con la parte que sigue.
        // Si a una parte que ya respondió le cambian cantidades o proveedor, se descarta su respuesta (como «Corregir pedido»).
        // Todo se guarda junto: o queda la división completa o no queda nada.
        g.MapPost("/{id:int}/dividir", async (int id, Division d, AppDb db) =>
        {
            var o = await db.Ordenes.Include(x => x.Produccion).FirstOrDefaultAsync(x => x.Id == id);
            if (o is null) return Results.NotFound();
            var empresaId = o.Produccion.EmpresaId;
            var grupo = await ConDetalle(db).Where(x => x.Np == o.Np && x.Produccion.EmpresaId == empresaId).ToListAsync();
            var partes = d.Partes ?? [];
            if (partes.Count < 2) return Resp.Mal("Divide en al menos 2 partes.");
            if (partes.Count > 20) return Resp.Mal("Máximo 20 partes.");
            if (partes.Where(p => p.Id is not null).GroupBy(p => p.Id).Any(x => x.Count() > 1)) return Resp.Mal("Una parte viene repetida.");

            var siguiente = grupo.Max(x => x.Parte ?? 0) + 1;
            var resultado = new List<Orden>();
            foreach (var p in partes)
            {
                var tallas = LimpiarTallas(p.Tallas).Where(t => t.Pedidas > 0).ToList();
                if (tallas.Count == 0) return Resp.Mal("Cada parte debe llevar piezas.");
                if (RevisarTallas(tallas) is string e2) return Resp.Mal(e2);

                if (p.Id is int pid)
                {
                    var x = grupo.FirstOrDefault(g => g.Id == pid);
                    if (x is null) return Resp.Mal("Esa parte no es de esta operación.");
                    var texto = NpTexto(x.Np, x.Parte ?? 0);
                    var cambia = x.ProveedorId != p.ProveedorId || !MismoPedido(x, tallas);
                    if (x.EntregadaEn is not null)
                    {
                        if (cambia || x.PrecioCentavos != p.PrecioCentavos || x.PrecioSegundaCentavos != p.PrecioSegundaCentavos)
                            return Resp.Choca($"La {texto} ya se entregó. Para cambiarla, reábrela.");
                        resultado.Add(x);
                        continue;
                    }
                    if (await RevisarCampos(db, empresaId, x.ProduccionId, x.Np, x.Parte, x.ProcesoId, p.ProveedorId, p.PrecioCentavos, p.PrecioSegundaCentavos, x.Id) is IResult e1) return e1;
                    if (cambia && x.RecibidoEn is not null) DescartarRespuesta(db, x);
                    if (!MismoPedido(x, tallas)) AplicarTallas(x, tallas.Select(t => t with { Primeras = 0, Segundas = 0 }).ToList());
                    x.ProveedorId = p.ProveedorId;
                    x.PrecioCentavos = p.PrecioCentavos;
                    x.PrecioSegundaCentavos = p.PrecioSegundaCentavos;
                    await Aprender(db, x.ProveedorId, x.ProcesoId);
                    resultado.Add(x);
                }
                else
                {
                    var parte = siguiente++;
                    if (parte > 99) return Resp.Mal("Máximo 99 partes por operación.");
                    if (await RevisarCampos(db, empresaId, o.ProduccionId, o.Np, parte, o.ProcesoId, p.ProveedorId, p.PrecioCentavos, p.PrecioSegundaCentavos, null) is IResult e1) return e1;
                    var nueva = new Orden
                    {
                        ProduccionId = o.ProduccionId,
                        Np = o.Np,
                        Parte = parte,
                        ProcesoId = o.ProcesoId,
                        ProveedorId = p.ProveedorId,
                        PrecioCentavos = p.PrecioCentavos,
                        PrecioSegundaCentavos = p.PrecioSegundaCentavos,
                    };
                    AplicarTallas(nueva, tallas.Select(t => t with { Primeras = 0, Segundas = 0 }).ToList());
                    db.Ordenes.Add(nueva);
                    await Aprender(db, nueva.ProveedorId, nueva.ProcesoId);
                    resultado.Add(nueva);
                }
            }

            await db.SaveChangesAsync();
            return Results.Ok(resultado.Select(Out).ToList());
        });

        // ---------- Corregir pedido: descarta la respuesta del proveedor (mismo enlace, formulario abierto otra vez) ----------
        g.MapPost("/{id:int}/corregir-pedido", async (int id, AppDb db) =>
        {
            var o = await ConDetalle(db).FirstOrDefaultAsync(x => x.Id == id);
            if (o is null) return Results.NotFound();
            if (o.EntregadaEn is not null) return Resp.Choca("La entrega ya se registró.");

            DescartarRespuesta(db, o);
            await db.SaveChangesAsync();
            return Results.Ok(Out(o));
        });
    }

    // =====================================================================
    //  Consultas y salida
    // =====================================================================

    private static IQueryable<Orden> ConDetalle(AppDb db) =>
        db.Ordenes.Include(o => o.Tallas).Include(o => o.LotesSegundas).AsSplitQuery();

    private static OrdenOut Out(Orden o) => new(
        o.Id, o.ProduccionId, o.Np, o.ProcesoId, o.ProveedorId,
        o.PrecioCentavos, o.PrecioSegundaCentavos, o.Comentario ?? "",
        o.Token, o.RecibidoEn, Cita(o.CitaPropuesta), Cita(o.CitaConfirmada),
        o.CreadoEn,
        o.Tallas.OrderBy(t => t.Posicion).Select(t => new TallaDto(t.Talla, t.Pedidas, t.Primeras, t.Segundas)).ToList(),
        o.LotesSegundas.OrderBy(l => l.Id).Select(l => new LoteDto(l.Cantidad, l.PrecioCentavos, l.Talla, l.Motivo)).ToList(),
        o.EntregadaEn, o.RecibioNombre, o.NotaEntrega,
        o.DeclaradoJson is null ? null : JsonSerializer.Deserialize<List<TallaDto>>(o.DeclaradoJson, Json),
        o.Parte);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Recepción (producción o empaque) no ve precios ni importes.</summary>
    internal static bool SinPrecios(ClaimsPrincipal yo) => yo.IsInRole(Roles.RecepcionProduccion) || yo.IsInRole(Roles.RecepcionEmpaque);

    /// <summary>Lo que se le manda a cada quien: a recepción, sin precios.</summary>
    /// <summary>Descarta la respuesta del proveedor (conteo, cita, lotes) y deja el registro en el historial.
    /// El enlace es el mismo: el proveedor vuelve a llenar el formulario.</summary>
    private static void DescartarRespuesta(AppDb db, Orden o)
    {
        db.CambiosOrden.Add(new CambioOrden
        {
            OrdenId = o.Id,
            Accion = "corregir-pedido",
            Detalle = JsonSerializer.Serialize(new
            {
                tallas = o.Tallas.OrderBy(t => t.Posicion).Select(t => new TallaDto(t.Talla, t.Pedidas, t.Primeras, t.Segundas)),
                comentario = o.Comentario,
                citaPropuesta = Cita(o.CitaPropuesta),
                citaConfirmada = Cita(o.CitaConfirmada),
                recibidoEn = o.RecibidoEn,
            }, Json),
            RegistradoEn = DateTime.UtcNow,
        });
        foreach (var t in o.Tallas)
        {
            t.Primeras = 0;
            t.Segundas = 0;
        }
        o.LotesSegundas.Clear();
        o.RecibidoEn = null;
        o.CitaPropuesta = null;
        o.CitaConfirmada = null;
        o.DeclaradoJson = null;
        o.PedidoCorregidoEn = DateTime.UtcNow;
    }

    private static OrdenOut Para(ClaimsPrincipal yo, OrdenOut o) =>
        SinPrecios(yo) ? o with { PrecioCentavos = 0, PrecioSegundaCentavos = 0, LotesSegundas = new List<LoteDto>() } : o;

    /// <summary>Almacén (calendario) de un proceso: el que eligió el admin, o la regla de fábrica si no ha elegido:
    /// Confección → Empaque; todo lo demás → Producción.</summary>
    internal static string AlmacenDe(string nombre, string? almacen) =>
        almacen ?? (EsConfeccion(nombre) ? Almacenes.Empaque : Almacenes.Produccion);

    /// <summary>¿Es Confección? ("Confeccion", "confección"… cuentan igual).</summary>
    internal static bool EsConfeccion(string nombre) =>
        string.Concat(nombre.Normalize(System.Text.NormalizationForm.FormD).Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark))
            .Trim().Equals("confeccion", StringComparison.OrdinalIgnoreCase);

    private static bool Igual(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>¿Las tallas nuevas piden lo mismo (mismas tallas y mismas pedidas) que las actuales?</summary>
    private static bool MismoPedido(Orden o, List<TallaDto> nuevas) =>
        nuevas.Count == o.Tallas.Count
        && nuevas.All(n => o.Tallas.Any(t => Igual(t.Talla, n.Talla) && t.Pedidas == n.Pedidas));

    internal static string? Cita(DateTime? d) => d?.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);

    private static readonly string[] FormatosCita = ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"];

    internal static DateTime? LeerCita(string s) =>
        DateTime.TryParseExact(s.Trim(), FormatosCita, CultureInfo.InvariantCulture, DateTimeStyles.None, out var f)
            ? f
            : null;

    // =====================================================================
    //  Validaciones (null = todo bien)
    // =====================================================================

    /// <summary>Operación como se muestra: 1234, o 1234.1 si es una parte.</summary>
    internal static string NpTexto(long np, int? parte) => parte is int p ? $"{np}.{p}" : np.ToString(CultureInfo.InvariantCulture);

    /// <param name="produccionId">OP a la que va (0 si es una OP nueva).</param>
    private static async Task<IResult?> RevisarCampos(
        AppDb db, int empresaId, int produccionId, long np, int? parte, int procesoId, int proveedorId, long precio, long precioSegunda, int? excepto)
    {
        if (np <= 0) return Resp.Mal("La operación debe ser un número mayor a 0.");
        if (parte is < 1 or > 99) return Resp.Mal("La parte va del 1 al 99 (1234.1).");
        if (precio < 0 || precioSegunda < 0) return Resp.Mal("Los precios no pueden ser negativos.");
        if (!await db.Procesos.AnyAsync(x => x.Id == procesoId)) return Resp.Mal("Ese proceso no existe.");
        if (!await db.Proveedores.AnyAsync(x => x.Id == proveedorId)) return Resp.Mal("Ese proveedor no existe.");

        // Operación (con su parte) única por empresa (no lo puede forzar SQLite porque la empresa vive en la producción).
        // Partes: 1234, 1234.1, 1234.2… son el mismo proceso de SAP repartido a mano: misma OP y mismo proceso.
        var mismos = await db.Ordenes
            .Where(o => o.Np == np && o.Produccion.EmpresaId == empresaId && o.Id != excepto)
            .Select(o => new { o.Parte, o.ProduccionId, o.ProcesoId })
            .ToListAsync();
        if (mismos.Any(o => o.Parte == parte))
            return Resp.Choca($"La operación {NpTexto(np, parte)} ya existe en esa empresa.");
        if (mismos.Any(o => o.ProduccionId != produccionId || o.ProcesoId != procesoId))
            return Resp.Choca($"La operación {np} ya está en otra OP o con otro proceso: sus partes van en la misma OP y el mismo proceso.");
        return null;
    }

    private static string? RevisarTallas(List<TallaDto> tallas)
    {
        if (tallas.Count == 0) return "Agrega al menos una talla.";
        var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in tallas)
        {
            if (t.Talla.Length == 0 || t.Talla.Length > 10) return "Cada talla necesita un nombre de hasta 10 caracteres.";
            if (!vistas.Add(t.Talla)) return $"La talla {t.Talla} está repetida.";
            if (t.Pedidas < 0 || t.Primeras < 0 || t.Segundas < 0) return $"Talla {t.Talla}: no puede haber cantidades negativas.";
            // Pedir 0 de una talla no tiene sentido (y el proveedor no podría mandar nada)
            if (t.Pedidas == 0) return $"Talla {t.Talla}: pon cuántas piezas se piden, o quita esa talla.";
            // Pueden llegar más de las pedidas: se registran tal cual (en recepción se decide qué se anota)
        }
        return null;
    }

    /// <summary>Igual que erroresLotes del front: por talla, no puede haber más con precio especial que segundas.</summary>
    internal static string? RevisarLotes(List<LoteDto> lotes, List<TallaDto> tallas)
    {
        var segundasPorTalla = tallas.ToDictionary(t => t.Talla, t => t.Segundas, StringComparer.Ordinal);
        foreach (var l in lotes)
        {
            if (l.Cantidad <= 0) return "Cada precio especial necesita al menos 1 pieza.";
            if (l.PrecioCentavos < 0) return "Los precios no pueden ser negativos.";
            if (l.Motivo is { Length: > 200 }) return "El motivo puede tener hasta 200 caracteres.";
            if (l.Talla is not null && !segundasPorTalla.ContainsKey(l.Talla)) return $"La talla {l.Talla} no está en esta orden.";
        }

        var totalSegundas = tallas.Sum(t => t.Segundas);
        var totalLotes = lotes.Sum(l => l.Cantidad);
        if (totalLotes > totalSegundas)
            return $"Hay {totalLotes} segundas con precio especial pero solo {totalSegundas} de segunda.";

        foreach (var grupo in lotes.Where(l => l.Talla is not null).GroupBy(l => l.Talla!))
        {
            var n = grupo.Sum(l => l.Cantidad);
            var hay = segundasPorTalla[grupo.Key];
            if (n > hay) return $"{grupo.Key}: {n} con precio especial pero solo hay {hay} de segunda.";
        }
        return null;
    }

    internal static string? RevisarComentario(string? s) =>
        s is { Length: > 1000 } ? "El comentario puede tener hasta 1000 caracteres." : null;

    // =====================================================================
    //  Limpieza y aplicación
    // =====================================================================

    // " 16 eg " → "16EG" (igual que el catálogo de tallas)
    private static List<TallaDto> LimpiarTallas(List<TallaDto>? tallas) =>
        (tallas ?? []).Select(t => t with { Talla = string.Concat((t.Talla ?? "").Where(ch => !char.IsWhiteSpace(ch))).ToUpperInvariant() }).ToList();

    /// <summary>
    /// Solo informativo (Ajustes): el proveedor queda marcado como que hace ese proceso.
    /// No limita nada: al capturar siempre salen todos.
    /// </summary>
    private static async Task Aprender(AppDb db, int proveedorId, int procesoId)
    {
        if (!await db.ProveedorProcesos.AnyAsync(x => x.ProveedorId == proveedorId && x.ProcesoId == procesoId)
            && !db.ProveedorProcesos.Local.Any(x => x.ProveedorId == proveedorId && x.ProcesoId == procesoId))
            db.ProveedorProcesos.Add(new ProveedorProceso { ProveedorId = proveedorId, ProcesoId = procesoId });
    }

    private static List<LoteDto> LimpiarLotes(List<LoteDto> lotes) =>
        lotes.Select(l => l with
        {
            Talla = string.IsNullOrWhiteSpace(l.Talla) ? null : l.Talla.Trim().ToUpperInvariant(),
            Motivo = string.IsNullOrWhiteSpace(l.Motivo) ? null : l.Motivo.Trim(),
        }).ToList();

    internal static string? LimpiarComentario(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>
    /// Actualiza las tallas en su lugar (por nombre) en vez de borrar y recrear,
    /// para no chocar con el índice único (OrdenId, Talla).
    /// </summary>
    private static void AplicarTallas(Orden o, List<TallaDto> tallas)
    {
        var nuevas = new HashSet<string>(tallas.Select(t => t.Talla), StringComparer.OrdinalIgnoreCase);
        o.Tallas.RemoveAll(t => !nuevas.Contains(t.Talla));
        var actuales = o.Tallas.ToDictionary(t => t.Talla, StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < tallas.Count; i++)
        {
            var t = tallas[i];
            if (!actuales.TryGetValue(t.Talla, out var x))
            {
                x = new OrdenTalla();
                o.Tallas.Add(x);
            }
            x.Talla = t.Talla;
            x.Posicion = i;
            x.Pedidas = t.Pedidas;
            x.Primeras = t.Primeras;
            x.Segundas = t.Segundas;
        }
    }

    // =====================================================================
    //  Token del enlace: 10 caracteres al azar sin 0/O/1/l/i para que se pueda dictar ("k7f2m-9qxae")
    // =====================================================================

    private const string Alfabeto = "23456789abcdefghjkmnpqrstuvwxyz";

    private static async Task<string> TokenLibre(AppDb db)
    {
        while (true)
        {
            var s = RandomNumberGenerator.GetString(Alfabeto, 10);
            var token = $"{s[..5]}-{s[5..]}";
            // Incluye órdenes borradas: un enlace viejo nunca debe abrir una orden distinta
            if (!await db.Ordenes.IgnoreQueryFilters().AnyAsync(o => o.Token == token)) return token;
        }
    }
} 