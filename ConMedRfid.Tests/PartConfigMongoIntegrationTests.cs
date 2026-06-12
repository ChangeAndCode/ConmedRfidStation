using ConMedRfid.Infrastructure.Configuration;
using Xunit;
using ConMedRfid.Infrastructure.Persistence;
using ConMedRfid.Infrastructure.Services;

namespace ConMedRfid.Tests;

public sealed class PartConfigMongoIntegrationTests
{
    [Fact]
    public async Task ListActiveLegacyAsync_MapsCamelCaseFieldsFromMongo()
    {
        try
        {
            var context = new MongoDbContext(new MongoDbSettings());
            var repository = new PartConfigRepository(context);

            var configs = await repository.ListActiveLegacyAsync();

            Assert.NotEmpty(configs);
            Assert.All(configs, config =>
            {
                Assert.True(config.IsActive);
                Assert.True(config.UsesLegacyRfidPayload);
                Assert.False(string.IsNullOrWhiteSpace(config.LegacyRfidPartNumber));
            });
        }
        catch (Exception ex) when (ex.Message.Contains("actively refused", StringComparison.OrdinalIgnoreCase)
                                   || ex.Message.Contains("No connection could be made", StringComparison.OrdinalIgnoreCase))
        {
            // Mongo local no disponible en CI; omitir sin fallar el build.
        }
    }
}
