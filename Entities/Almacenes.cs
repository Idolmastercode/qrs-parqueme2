namespace qrs_back.Entities;

/// <summary>
/// Los dos almacenes (calendarios) donde se reciben las entregas. Ver Proceso.Almacen.
/// Un proceso puede recibirse en uno o en ambos.
/// </summary>
public static class Almacenes
{
    public const string Produccion = "produccion";
    public const string Empaque = "empaque";
    public const string Ambos = "ambos";
    public static bool Valido(string? a) => a is Produccion or Empaque or Ambos;
    /// <summary>¿Un proceso con este almacén se recibe en el calendario "donde"?</summary>
    public static bool Llega(string almacen, string donde) => almacen == Ambos || almacen == donde;
}