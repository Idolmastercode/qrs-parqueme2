namespace qrs_back.Entities;

/// <summary>
/// Ajustes generales que el admin cambia desde el panel (Ajustes → Tallas y almacén).
/// Clave → valor en texto. Si una clave no existe, el panel usa su valor de fábrica.
///   tallas               lista JSON de las tallas que salen para capturar rápido, en su orden
///   capacidad.produccion piezas por día que aguanta el almacén de Producción (Confección)
///   capacidad.empaque    piezas por día que aguanta el almacén de Empaque (todo lo demás)
/// </summary>
public class Ajuste
{
    public string Clave { get; set; } = "";
    public string Valor { get; set; } = "";
}