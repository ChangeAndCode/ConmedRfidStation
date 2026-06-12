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
    }

    public IMongoDatabase Database { get; }
    public IMongoCollection<PartConfigDocument> PartConfigs { get; }
    public IMongoCollection<ServiceOrderDocument> ServiceOrders { get; }
    public IMongoCollection<ProgrammingRecordDocument> ProgrammingRecords { get; }
    public IMongoCollection<ManualReadDocument> ManualReads { get; }
    public IMongoCollection<SingleScanReadDocument> SingleScanReads { get; }
    public IMongoCollection<DoubleScanReadDocument> DoubleScanReads { get; }
    public IMongoCollection<UserDocument> Users { get; }
    public IMongoCollection<GtinDocument> Gtins { get; }
    public IMongoCollection<RfidProgramDocument> RfidPrograms { get; }
    public IMongoCollection<VerificationReportDocument> VerificationReports { get; }
    public IMongoCollection<PrintInterruptionDocument> PrintInterruptions { get; }
    public IMongoCollection<ReportResponsiblesDocument> ReportResponsibles { get; }
    public IMongoCollection<ResponsibleDocument> Responsibles { get; }
    public IMongoCollection<ServiceOrderChangeRequestDocument> ServiceOrderChangeRequests { get; }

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
