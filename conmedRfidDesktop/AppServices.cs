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
    public static CaptureReadService CaptureReads { get; } = new(MongoContext);
    public static CatalogRepository Catalog { get; } = new(MongoContext);
    public static ServiceOrderManagementService ServiceOrderManagement { get; } = new(MongoContext);
    public static ActiveServiceOrderService ActiveServiceOrders { get; } = new(MongoContext);
    public static ServiceOrderGs1CatalogService ServiceOrderGs1Catalog { get; } = new(PartConfigs);
    public static ServiceOrderChangeRequestService ServiceOrderChangeRequests { get; } = new(MongoContext);
    public static AuthService Auth { get; } = new(MongoContext);
    public static UserManagementService UserManagement { get; } = new(MongoContext);
    public static VerificationReportService VerificationReports { get; } = new(MongoContext);
    public static PartConfigManagementService PartConfigManagement { get; } = new(MongoContext);
    public static GtinCatalogService GtinCatalog { get; } = new(MongoContext);
    public static RfidProgramCatalogService RfidProgramCatalog { get; } = new(MongoContext);
    public static ReportResponsiblesService ReportResponsibles { get; } = new(MongoContext);
    public static ResponsibleCatalogService ResponsibleCatalog { get; } = new(MongoContext);
    public static PrintInterruptionCatalogService PrintInterruptionCatalog { get; } = new(MongoContext);

    public static void RefreshMongoConnection() => MongoContext.RefreshConnection();

    public static TagProgrammingService CreateProgrammingService(RfidSerialService rfid) =>
        new(rfid);
}
