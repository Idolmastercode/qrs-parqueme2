namespace qrs_back.Entities;

/// <summary>
/// Una cuenta por persona (o una genérica si hace falta). El rol decide qué ve y qué puede hacer.
/// La contraseña nunca se guarda: solo su huella (PBKDF2, ver Seguridad/Contrasenas.cs).
/// </summary>
public class Usuario : IConFechas
{
    public int Id { get; set; }

    /// <summary>Con lo que entra: "juan", "recepcion1"… (sin distinguir mayúsculas).</summary>
    public string NombreUsuario { get; set; } = "";

    /// <summary>Nombre para mostrar: "Juan Pérez".</summary>
    public string Nombre { get; set; } = "";

    /// <summary>Uno de Roles.Todos (admin, consulta, produccion, recepcion_produccion, recepcion_empaque).</summary>
    public string Rol { get; set; } = Roles.Consulta;

    public string HuellaContrasena { get; set; } = "";

    /// <summary>Al crearla o resetearla el admin: al entrar, se pide una nueva.</summary>
    public bool DebeCambiarContrasena { get; set; }

    /// <summary>Desactivar en vez de borrar: lo que hizo sigue registrado a su nombre.</summary>
    public bool Activo { get; set; } = true;

    /// <summary>
    /// Cambia cada vez que cambia el rol, la contraseña o se desactiva:
    /// las sesiones abiertas con el sello viejo se cierran solas.
    /// </summary>
    public string Sello { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Último inicio de sesión.</summary>
    public DateTime? UltimoAccesoEn { get; set; }

    /// <summary>Última vez que usó el sistema (se actualiza cada pocos minutos mientras lo usa): "en línea".</summary>
    public DateTime? UltimaActividadEn { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime ActualizadoEn { get; set; }
}

/// <summary>Los 5 roles del sistema.</summary>
public static class Roles
{
    /// <summary>Todo, incluidos usuarios y ajustes.</summary>
    public const string Admin = "admin";
    /// <summary>Ve todo igual que admin, sin poder cambiar nada.</summary>
    public const string Consulta = "consulta";
    /// <summary>Crea y maneja órdenes (sus límites se afinan después).</summary>
    public const string Produccion = "produccion";
    /// <summary>Solo el calendario de Producción (Confección): recibe cantidades, sin precios.</summary>
    public const string RecepcionProduccion = "recepcion_produccion";
    /// <summary>Solo el calendario de Empaque (los demás procesos): recibe cantidades, sin precios.</summary>
    public const string RecepcionEmpaque = "recepcion_empaque";

    public static readonly string[] Todos = [Admin, Consulta, Produccion, RecepcionProduccion, RecepcionEmpaque];
}