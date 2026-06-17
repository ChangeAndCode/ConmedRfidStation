using System.Net;
using System.Text.Json;

namespace ConMedRfid.Infrastructure.Configuration;

public sealed class VerifyStationSettings
{
    public string? WriteStationHost { get; init; }
    public int MongoPort { get; init; } = MongoDbSettings.DefaultMongoPort;
}

public static class VerifyStationSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public static string SettingsFilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CONMED",
            "verify-station-settings.json");

    public static VerifyStationSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsFilePath))
            {
                return new VerifyStationSettings();
            }

            var json = File.ReadAllText(SettingsFilePath);
            return JsonSerializer.Deserialize<VerifyStationSettings>(json, JsonOptions)
                ?? new VerifyStationSettings();
        }
        catch
        {
            return new VerifyStationSettings();
        }
    }

    public static void Save(VerifyStationSettings settings)
    {
        var directory = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(SettingsFilePath, json);
    }

    public static string? TryGetConnectionString()
    {
        var settings = Load();
        if (string.IsNullOrWhiteSpace(settings.WriteStationHost))
        {
            return null;
        }

        var port = settings.MongoPort > 0 ? settings.MongoPort : MongoDbSettings.DefaultMongoPort;
        return $"mongodb://{settings.WriteStationHost.Trim()}:{port}";
    }

    public static string? TryValidateWriteStationHost(string? host)
    {
        var normalized = host?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return "Captura la IP de la PC de escritura.";
        }

        if (!IPAddress.TryParse(normalized, out _))
        {
            return "La IP no es valida.";
        }

        return null;
    }

    public static string? TryValidateMongoPort(string? portText)
    {
        if (string.IsNullOrWhiteSpace(portText))
        {
            return null;
        }

        if (!int.TryParse(portText.Trim(), out var port) || port is < 1 or > 65535)
        {
            return "El puerto debe estar entre 1 y 65535.";
        }

        return null;
    }

    public static string BuildConnectionString(string host, int port) =>
        $"mongodb://{host.Trim()}:{port}";
}
