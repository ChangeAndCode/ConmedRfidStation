using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Documents;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Persistence;

public sealed class MongoDbContext
{
    private static readonly object ConventionLock = new();
    private static bool _conventionsRegistered;

    private readonly MongoDbSettings _settings;
    private string _activeConnectionString = string.Empty;

    static MongoDbContext()
    {
        EnsureCamelCaseConventions();
    }

    public MongoDbContext(MongoDbSettings settings)
    {
        _settings = settings;
        EnsureCamelCaseConventions();
        RefreshConnection();
    }

    public void RefreshConnection()
    {
        var connectionString = _settings.ConnectionString;
        if (string.Equals(_activeConnectionString, connectionString, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var client = new MongoClient(connectionString);
        Database = client.GetDatabase(_settings.DatabaseName);
        PartConfigs = Database.GetCollection<PartConfigDocument>(MongoCollectionNames.PartConfigs);
        ServiceOrders = Database.GetCollection<ServiceOrderDocument>(MongoCollectionNames.ServiceOrders);
        ProgrammingRecords = Database.GetCollection<ProgrammingRecordDocument>(MongoCollectionNames.ProgrammingRecords);
        ManualReads = Database.GetCollection<ManualReadDocument>(MongoCollectionNames.ManualReads);
        SingleScanReads = Database.GetCollection<SingleScanReadDocument>(MongoCollectionNames.SingleScanReads);
        DoubleScanReads = Database.GetCollection<DoubleScanReadDocument>(MongoCollectionNames.DoubleScanReads);
        Users = Database.GetCollection<UserDocument>(MongoCollectionNames.Users);
        Gtins = Database.GetCollection<GtinDocument>(MongoCollectionNames.Gtins);
        RfidPrograms = Database.GetCollection<RfidProgramDocument>(MongoCollectionNames.RfidPrograms);
        VerificationReports = Database.GetCollection<VerificationReportDocument>(MongoCollectionNames.VerificationReports);
        PrintInterruptions = Database.GetCollection<PrintInterruptionDocument>(MongoCollectionNames.PrintInterruptions);
        ReportResponsibles = Database.GetCollection<ReportResponsiblesDocument>(MongoCollectionNames.ReportResponsibles);
        Responsibles = Database.GetCollection<ResponsibleDocument>(MongoCollectionNames.Responsibles);
        ServiceOrderChangeRequests = Database.GetCollection<ServiceOrderChangeRequestDocument>(
            MongoCollectionNames.ServiceOrderChangeRequests);
        _activeConnectionString = connectionString;
    }

    public IMongoDatabase Database { get; private set; } = null!;
    public IMongoCollection<PartConfigDocument> PartConfigs { get; private set; } = null!;
    public IMongoCollection<ServiceOrderDocument> ServiceOrders { get; private set; } = null!;
    public IMongoCollection<ProgrammingRecordDocument> ProgrammingRecords { get; private set; } = null!;
    public IMongoCollection<ManualReadDocument> ManualReads { get; private set; } = null!;
    public IMongoCollection<SingleScanReadDocument> SingleScanReads { get; private set; } = null!;
    public IMongoCollection<DoubleScanReadDocument> DoubleScanReads { get; private set; } = null!;
    public IMongoCollection<UserDocument> Users { get; private set; } = null!;
    public IMongoCollection<GtinDocument> Gtins { get; private set; } = null!;
    public IMongoCollection<RfidProgramDocument> RfidPrograms { get; private set; } = null!;
    public IMongoCollection<VerificationReportDocument> VerificationReports { get; private set; } = null!;
    public IMongoCollection<PrintInterruptionDocument> PrintInterruptions { get; private set; } = null!;
    public IMongoCollection<ReportResponsiblesDocument> ReportResponsibles { get; private set; } = null!;
    public IMongoCollection<ResponsibleDocument> Responsibles { get; private set; } = null!;
    public IMongoCollection<ServiceOrderChangeRequestDocument> ServiceOrderChangeRequests { get; private set; } = null!;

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
