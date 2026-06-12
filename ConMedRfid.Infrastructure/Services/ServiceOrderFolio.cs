using ConMedRfid.Infrastructure.Documents;

namespace ConMedRfid.Infrastructure.Services;

public static class ServiceOrderFolio
{
    private static readonly IReadOnlyDictionary<string, string> PrefixByMode =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ServiceOrderReadingModes.Manual] = "ML",
            [ServiceOrderReadingModes.SingleScan] = "LS",
            [ServiceOrderReadingModes.DoubleScan] = "DL",
        };

    private static readonly TimeZoneInfo MexicoCity = TimeZoneInfo.FindSystemTimeZoneById(
        OperatingSystem.IsWindows() ? "Central Standard Time (Mexico)" : "America/Mexico_City");

    public static string Build(string readingMode, DateTime instant)
    {
        if (!PrefixByMode.TryGetValue(readingMode, out var prefix))
        {
            throw new InvalidOperationException("El modo de lectura no es valido");
        }

        var local = TimeZoneInfo.ConvertTimeFromUtc(
            instant.Kind == DateTimeKind.Utc ? instant : instant.ToUniversalTime(),
            MexicoCity);

        return $"{prefix}{local:yyyyMMddHHmmss}";
    }
}
