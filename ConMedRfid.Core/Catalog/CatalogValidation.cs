using System.Text.RegularExpressions;

namespace ConMedRfid.Core.Catalog;

public static class CatalogValidation
{
    public const int RfidProgramMaxLength = 20;
    public const int PrintInterruptionTitleMaxLength = 160;
    public const int RepresentativeNameMaxLength = 120;
    public const int RepresentativeNameMinLength = 3;

    private static readonly Regex GtinPattern = new(@"^\d{14}$", RegexOptions.Compiled);
    private static readonly Regex RepresentativeNamePattern = new(
        @"^[A-Za-zÁÉÍÓÚÜÑáéíóúüñ'. -]+$",
        RegexOptions.Compiled);
    private static readonly Regex LegacyPartPattern = new(@"^[\x20-\x7E]+$", RegexOptions.Compiled);

    public static string NormalizeGtin(string value)
    {
        var normalized = value.Trim();
        if (!GtinPattern.IsMatch(normalized))
        {
            throw new InvalidOperationException("El GTIN debe contener exactamente 14 digitos numericos");
        }

        return normalized;
    }

    public static string NormalizeRfidProgram(string value)
    {
        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length == 0)
        {
            throw new InvalidOperationException("El RFID program es obligatorio");
        }

        if (normalized.Length > RfidProgramMaxLength)
        {
            throw new InvalidOperationException(
                $"El RFID program no debe exceder {RfidProgramMaxLength} caracteres");
        }

        return normalized;
    }

    public static string NormalizeRepresentativeName(string value, string fieldName)
    {
        var normalized = Regex.Replace(value.Trim(), @"\s+", " ");
        if (normalized.Length < RepresentativeNameMinLength)
        {
            throw new InvalidOperationException($"El campo {fieldName} debe tener al menos 3 caracteres");
        }

        if (normalized.Length > RepresentativeNameMaxLength)
        {
            throw new InvalidOperationException($"El campo {fieldName} no puede exceder 120 caracteres");
        }

        if (!RepresentativeNamePattern.IsMatch(normalized))
        {
            throw new InvalidOperationException($"El campo {fieldName} solo permite letras y separadores de nombre");
        }

        return normalized;
    }

    public static string NormalizePrintInterruptionTitle(string value)
    {
        var normalized = Regex.Replace(value.Trim(), @"\s+", " ");
        if (normalized.Length < 3)
        {
            throw new InvalidOperationException("El titulo debe tener al menos 3 caracteres");
        }

        if (normalized.Length > PrintInterruptionTitleMaxLength)
        {
            throw new InvalidOperationException("El titulo no puede exceder 160 caracteres");
        }

        return normalized;
    }

    public static string NormalizePartNumber(string value)
    {
        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length == 0)
        {
            throw new InvalidOperationException("El numero de parte es obligatorio");
        }

        return normalized;
    }

    public static string NormalizeReadingMode(string value)
    {
        var normalized = value.Trim().ToLowerInvariant();
        if (normalized is not ("manual" or "single_scan" or "double_scan"))
        {
            throw new InvalidOperationException("El modo de lectura no es valido");
        }

        return normalized;
    }

    public static string? NormalizeOptionalGtin(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return NormalizeGtin(value);
    }

    public static string? NormalizeOptionalRfidProgram(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return NormalizeRfidProgram(value);
    }

    public static int? NormalizePositiveInteger(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!int.TryParse(value.Trim(), out var parsed) || parsed <= 0)
        {
            throw new InvalidOperationException($"El campo {fieldName} debe ser un numero mayor a cero");
        }

        return parsed;
    }
}
