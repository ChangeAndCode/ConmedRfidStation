using System.Text.RegularExpressions;

namespace ConMedRfid.Core.Auth;

public static class AuthValidation
{
    private static readonly Regex EmailPattern = new(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.Compiled);

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public static void ValidateUsername(string username)
    {
        var trimmed = username.Trim();
        if (trimmed.Length < 3)
        {
            throw new InvalidOperationException("El usuario debe tener al menos 3 caracteres");
        }

        if (trimmed.Length > 50)
        {
            throw new InvalidOperationException("El usuario no puede exceder 50 caracteres");
        }
    }

    public static void ValidateEmail(string email)
    {
        if (!EmailPattern.IsMatch(email))
        {
            throw new InvalidOperationException("El correo no es valido");
        }
    }

    public static void ValidatePassword(string password)
    {
        if (password.Length < 8)
        {
            throw new InvalidOperationException("La contraseña debe tener al menos 8 caracteres");
        }

        if (password.Length > 72)
        {
            throw new InvalidOperationException("La contraseña no puede exceder 72 caracteres");
        }
    }
}
