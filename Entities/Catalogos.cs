namespace qrs_back.Entities;

/// <summary>American Polo, Cartoonia, Cotton &amp; Print, MJCO. La OP y el NP son únicos dentro de cada una.</summary>
public class Empresa : Catalogo { }

/// <summary>Tiendas: Liverpool, Coppel…</summary>
public class Cliente : Catalogo { }

/// <summary>Maquileros. Siempre se llaman "proveedor" en todo el sistema.</summary>
public class Proveedor : Catalogo
{
    /// <summary>Procesos que hace (Mara → Bordado). Sirve para ofrecer solo a los que hacen ese proceso al crear una orden.</summary>
    public List<ProveedorProceso> Procesos { get; set; } = [];
}

/// <summary>Bordado, Estampado, Confección, Piedra…</summary>
public class Proceso : Catalogo
{
    /// <summary>
    /// En qué calendario (almacén) se recibe: "produccion", "empaque" o "ambos". Lo cambia el admin en Ajustes → Catálogos.
    /// null = la regla de fábrica: Confección → empaque, todo lo demás → produccion.
    /// </summary>
    public string? Almacen { get; set; }
}

/// <summary>Qué proveedor hace qué proceso. Uno puede hacer varios.</summary>
public class ProveedorProceso
{
    public int ProveedorId { get; set; }
    public Proveedor Proveedor { get; set; } = null!;
    public int ProcesoId { get; set; }
    public Proceso Proceso { get; set; } = null!;

    /// <summary>
    /// Precio fijo por pieza de este proveedor en ESTE proceso, en centavos (opcional; pensado para los internos).
    /// Ej.: Pedro Páramo hace Confección a $8.50 y Estampado a $4.00.
    /// Solo sirve para llenar el precio al crear una orden con ese proveedor y ese proceso: se puede cambiar en la orden,
    /// y cambiarlo aquí no toca las órdenes ya hechas (cada orden guarda su propio precio).
    /// </summary>
    public long? PrecioCentavos { get; set; }
}