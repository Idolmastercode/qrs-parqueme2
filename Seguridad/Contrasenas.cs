using System.Security.Cryptography;

namespace qrs_back.Seguridad;

/// <summary>
/// Huella de contraseña con PBKDF2-SHA256 (lo que recomienda .NET, sin paquetes extra).
/// Formato guardado: "pbkdf2$iteraciones$sal$huella" (sal y huella en Base64).
/// </summary>
public static class Contrasenas
{
    private const int Iteraciones = 120_000;
    private const int LargoSal = 16;
    private const int LargoHuella = 32;
    public const int Minimo = 6;

    public static string Huella(string contrasena)
    {
        var sal = RandomNumberGenerator.GetBytes(LargoSal);
        var huella = Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, Iteraciones, HashAlgorithmName.SHA256, LargoHuella);
        return $"pbkdf2${Iteraciones}${Convert.ToBase64String(sal)}${Convert.ToBase64String(huella)}";
    }

    public static bool Verificar(string contrasena, string guardada)
    {
        var partes = guardada.Split('$');
        if (partes.Length != 4 || partes[0] != "pbkdf2" || !int.TryParse(partes[1], out var iteraciones)) return false;
        try
        {
            var sal = Convert.FromBase64String(partes[2]);
            var esperada = Convert.FromBase64String(partes[3]);
            var calculada = Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, iteraciones, HashAlgorithmName.SHA256, esperada.Length);
            return CryptographicOperations.FixedTimeEquals(calculada, esperada);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Null si está bien; si no, el motivo.</summary>
    public static string? Revisar(string? contrasena) =>
        string.IsNullOrEmpty(contrasena) || contrasena.Length < Minimo ? $"La contraseña debe tener al menos {Minimo} caracteres."
        : contrasena.Length > 100 ? "La contraseña es demasiado larga."
        : null;
}