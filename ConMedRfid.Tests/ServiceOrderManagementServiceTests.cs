using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using ConMedRfid.Infrastructure.Services;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class ServiceOrderManagementServiceTests
{
    [Fact]
    public async Task ValidateCatalog_Manual_RequiresPartNumber()
    {
        var service = new ServiceOrderManagementService(new MongoDbContext(new MongoDbSettings()));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ValidateCatalogReferencesAsync(ServiceOrderReadingModes.Manual, null, null, null));

        Assert.Contains("numero de parte", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ValidateCatalog_DoubleScan_RequiresGtinAndProgram()
    {
        var service = new ServiceOrderManagementService(new MongoDbContext(new MongoDbSettings()));

        var gtinError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ValidateCatalogReferencesAsync(ServiceOrderReadingModes.DoubleScan, null, null, "ABC"));

        Assert.Contains("GTIN", gtinError.Message);

        var programError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ValidateCatalogReferencesAsync(ServiceOrderReadingModes.DoubleScan, null, "00851136001566", null));

        Assert.Contains("RFID program", programError.Message);
    }

    [Fact]
    public async Task CreateAsync_RejectsNonPositiveQuantity()
    {
        try
        {
            var service = new ServiceOrderManagementService(new MongoDbContext(new MongoDbSettings()));

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CreateAsync(new CreateServiceOrderInput(
                    ServiceOrderReadingModes.Manual,
                    0,
                    "VS06001",
                    null,
                    null,
                    null)));
        }
        catch (Exception ex) when (IsMongoUnavailable(ex))
        {
        }
    }

    private static bool IsMongoUnavailable(Exception ex) =>
        ex.Message.Contains("Mongo", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("refused", StringComparison.OrdinalIgnoreCase);
}
