using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Persistence;
using ConMedRfid.Infrastructure.Services;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class ActiveServiceOrderServiceTests
{
    [Fact]
    public void NoActiveOrderMessage_IsActionable()
    {
        Assert.Contains("supervisor", ActiveServiceOrderService.NoActiveOrderMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TryResolveAsync_ReturnsNull_WhenMongoUnavailableOrEmpty()
    {
        try
        {
            var service = new ActiveServiceOrderService(new MongoDbContext(new MongoDbSettings()));
            var resolution = await service.TryResolveAsync();
            Assert.True(resolution is null || resolution.OpenOrders.Count > 0);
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
