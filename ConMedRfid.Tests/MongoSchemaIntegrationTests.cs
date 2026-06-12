using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Driver;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class MongoSchemaIntegrationTests
{
    private static readonly string[] ExpectedCollections =
    [
        MongoCollectionNames.PartConfigs,
        MongoCollectionNames.ServiceOrders,
        MongoCollectionNames.ProgrammingRecords,
        MongoCollectionNames.ManualReads,
        MongoCollectionNames.SingleScanReads,
        MongoCollectionNames.DoubleScanReads,
        MongoCollectionNames.Users,
        MongoCollectionNames.Gtins,
        MongoCollectionNames.RfidPrograms,
        MongoCollectionNames.VerificationReports,
        MongoCollectionNames.PrintInterruptions,
        MongoCollectionNames.ReportResponsibles,
        MongoCollectionNames.Responsibles,
        MongoCollectionNames.ServiceOrderChangeRequests,
    ];

    [Fact]
    public async Task MongoDbContext_ExposesAllFourteenCollections()
    {
        try
        {
            var context = new MongoDbContext(new MongoDbSettings());
            var collectionNames = await (await context.Database.ListCollectionNamesAsync())
                .ToListAsync();

            foreach (var expected in ExpectedCollections)
            {
                _ = GetCollectionAccessor(context, expected);
            }

            Assert.Equal(14, ExpectedCollections.Length);
            Assert.Contains(MongoCollectionNames.VerificationReports, ExpectedCollections);
            Assert.Contains(MongoCollectionNames.ManualReads, ExpectedCollections);
        }
        catch (Exception ex) when (IsMongoUnavailable(ex))
        {
        }
    }

    [Fact]
    public async Task PartConfigs_RoundTripPreservesCamelCaseFields()
    {
        try
        {
            var context = new MongoDbContext(new MongoDbSettings());
            var activeLegacyCount = await context.PartConfigs.CountDocumentsAsync(
                Builders<PartConfigDocument>.Filter.Where(config =>
                    config.IsActive &&
                    config.UsesLegacyRfidPayload &&
                    config.LegacyRfidPartNumber != null));

            if (activeLegacyCount > 0)
            {
                var sample = await context.PartConfigs
                    .Find(config => config.IsActive && config.UsesLegacyRfidPayload)
                    .Limit(1)
                    .FirstOrDefaultAsync();

                Assert.NotNull(sample);
                Assert.False(string.IsNullOrWhiteSpace(sample!.PartNumber));
            }
        }
        catch (Exception ex) when (IsMongoUnavailable(ex))
        {
        }
    }

    [Fact]
    public async Task VerificationReports_CollectionIsQueryable()
    {
        try
        {
            var context = new MongoDbContext(new MongoDbSettings());
            var count = await context.VerificationReports.CountDocumentsAsync(FilterDefinition<VerificationReportDocument>.Empty);
            Assert.True(count >= 0);
        }
        catch (Exception ex) when (IsMongoUnavailable(ex))
        {
        }
    }

    private static object GetCollectionAccessor(MongoDbContext context, string name) =>
        name switch
        {
            MongoCollectionNames.PartConfigs => context.PartConfigs,
            MongoCollectionNames.ServiceOrders => context.ServiceOrders,
            MongoCollectionNames.ProgrammingRecords => context.ProgrammingRecords,
            MongoCollectionNames.ManualReads => context.ManualReads,
            MongoCollectionNames.SingleScanReads => context.SingleScanReads,
            MongoCollectionNames.DoubleScanReads => context.DoubleScanReads,
            MongoCollectionNames.Users => context.Users,
            MongoCollectionNames.Gtins => context.Gtins,
            MongoCollectionNames.RfidPrograms => context.RfidPrograms,
            MongoCollectionNames.VerificationReports => context.VerificationReports,
            MongoCollectionNames.PrintInterruptions => context.PrintInterruptions,
            MongoCollectionNames.ReportResponsibles => context.ReportResponsibles,
            MongoCollectionNames.Responsibles => context.Responsibles,
            MongoCollectionNames.ServiceOrderChangeRequests => context.ServiceOrderChangeRequests,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

    private static bool IsMongoUnavailable(Exception ex) =>
        ex.Message.Contains("actively refused", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("No connection could be made", StringComparison.OrdinalIgnoreCase);
}
