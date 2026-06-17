using ConMedRfid.Infrastructure.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Persistence;

public static class MongoDbConnectionProbe
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    public static async Task EnsureAvailableAsync(
        string connectionString,
        string databaseName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = MongoClientSettings.FromConnectionString(connectionString);
            settings.ServerSelectionTimeout = DefaultTimeout;
            settings.ConnectTimeout = DefaultTimeout;

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(DefaultTimeout);

            var client = new MongoClient(settings);
            await client
                .GetDatabase(databaseName)
                .RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: timeout.Token);
        }
        catch (OperationCanceledException)
        {
            throw new InvalidOperationException(BuildUnavailableMessage(connectionString));
        }
        catch (Exception)
        {
            throw new InvalidOperationException(BuildUnavailableMessage(connectionString));
        }
    }

    private static string BuildUnavailableMessage(string connectionString)
    {
        var endpoint = TryDescribeEndpoint(connectionString);
        return $"No se pudo conectar a MongoDB en {endpoint}. "
            + "Verifica la IP de la PC de escritura, que MongoDB este activo y el firewall del puerto 27017.";
    }

    private static string TryDescribeEndpoint(string connectionString)
    {
        try
        {
            var url = new MongoUrl(connectionString);
            var host = url.Server?.Host;
            if (string.IsNullOrWhiteSpace(host))
            {
                return connectionString;
            }

            var port = url.Server?.Port ?? MongoDbSettings.DefaultMongoPort;
            return $"{host}:{port}";
        }
        catch
        {
            return connectionString;
        }
    }
}
