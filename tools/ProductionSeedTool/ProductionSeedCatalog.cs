using ConMedRfid.Infrastructure.Documents;

namespace ProductionSeedTool;

internal static class ProductionSeedCatalog
{
    public static readonly string[] CollectionNames =
    [
        MongoCollectionNames.PartConfigs,
        MongoCollectionNames.Gtins,
        MongoCollectionNames.RfidPrograms,
        MongoCollectionNames.Users,
        MongoCollectionNames.ReportResponsibles,
        MongoCollectionNames.Responsibles,
        MongoCollectionNames.PrintInterruptions,
    ];
}
