using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Documents;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Persistence;

public sealed class MongoDbContext
{
    private static readonly object ConventionLock = new();
    private static bool _conventionsRegistered;

    static MongoDbContext()
    {
        EnsureCamelCaseConventions();
    }

    public MongoDbContext(MongoDbSettings settings)
    {
        EnsureCamelCaseConventions();

        var client = new MongoClient(settings.ConnectionString);
        Database = client.GetDatabase(settings.DatabaseName);
        PartConfigs = Database.GetCollection<PartConfigDocument>("partconfigs");
        ServiceOrders = Database.GetCollection<ServiceOrderDocument>("serviceorders");
        ProgrammingRecords = Database.GetCollection<ProgrammingRecordDocument>("programmingrecords");
    }

    public IMongoDatabase Database { get; }
    public IMongoCollection<PartConfigDocument> PartConfigs { get; }
    public IMongoCollection<ServiceOrderDocument> ServiceOrders { get; }
    public IMongoCollection<ProgrammingRecordDocument> ProgrammingRecords { get; }

    private static void EnsureCamelCaseConventions()
    {
        if (_conventionsRegistered)
        {
            return;
        }

        lock (ConventionLock)
        {
            if (_conventionsRegistered)
            {
                return;
            }

            var conventionPack = new ConventionPack
            {
                new CamelCaseElementNameConvention(),
            };

            ConventionRegistry.Register("ConMedRfidCamelCase", conventionPack, _ => true);
            _conventionsRegistered = true;
        }
    }
}
