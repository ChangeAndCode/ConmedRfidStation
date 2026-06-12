namespace ConMedRfid.Core.Gs1;

public static class Gs1BarcodeComposer
{
    public static string BuildSingleScanBarcode(string gtin, string manufactureDate, string lot) =>
        $"01{NormalizeGtin14(gtin)}11{RequireValue(manufactureDate, "manufactureDate")}10{RequireValue(lot, "lot")}";

    public static string BuildDoubleScanFirstBarcode(string gtin) =>
        $"01{NormalizeGtin14(gtin)}";

    public static string BuildDoubleScanSecondBarcode(string manufactureDate, string lot) =>
        $"11{RequireValue(manufactureDate, "manufactureDate")}10{RequireValue(lot, "lot")}";

    private static string NormalizeGtin14(string gtin)
    {
        var digits = gtin.Trim();
        if (digits.Length == 0 || digits.Length > 14 || !digits.All(char.IsDigit))
        {
            throw new InvalidOperationException("El GTIN no es valido");
        }

        return digits.PadLeft(14, '0');
    }

    private static string RequireValue(string value, string fieldName)
    {
        var normalized = value.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new InvalidOperationException($"El campo {fieldName} es obligatorio");
        }

        return normalized;
    }
}
