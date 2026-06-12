using ConMedRfid.Core.Legacy;
using ConMedRfid.Core.Rfid;
using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Persistence;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop;

public static class AppServices
{
    public static MongoDbSettings MongoSettings { get; } = new();
    public static MongoDbContext MongoContext { get; } = new(MongoSettings);
    public static PartConfigRepository PartConfigs { get; } = new(MongoContext);
    public static ServiceOrderRepository ServiceOrders { get; } = new(MongoContext);
    public static ProgrammingRecordRepository ProgrammingRecords { get; } = new(MongoContext);
    public static PartConfigCatalogService PartConfigCatalog { get; } = new(PartConfigs);

    public static TagProgrammingService CreateProgrammingService(RfidSerialService rfid) =>
        new(rfid);
}
