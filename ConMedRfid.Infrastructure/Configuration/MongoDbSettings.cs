namespace ConMedRfid.Infrastructure.Configuration;

public sealed class MongoDbSettings
{
    public const int DefaultMongoPort = 27017;
    public const string DefaultConnectionString = "mongodb://127.0.0.1:27017";
    public const string DefaultDatabaseName = "conmed-rfid";

    public string ConnectionString { get; init; } = ResolveConnectionString();

    public string DatabaseName { get; init; } =
        Environment.GetEnvironmentVariable("CONMED_MONGODB_DB_NAME")
        ?? Environment.GetEnvironmentVariable("MONGODB_DB_NAME")
        ?? DefaultDatabaseName;

    private static string ResolveConnectionString()
    {
        var fromEnv = Environment.GetEnvironmentVariable("CONMED_MONGODB_URI")
            ?? Environment.GetEnvironmentVariable("MONGODB_URI");
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return fromEnv.Trim();
        }

        return VerifyStationSettingsStore.TryGetConnectionString() ?? DefaultConnectionString;
    }
}
