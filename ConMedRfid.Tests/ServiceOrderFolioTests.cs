using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class ServiceOrderFolioTests
{
    [Theory]
    [InlineData(ServiceOrderReadingModes.Manual, "ML")]
    [InlineData(ServiceOrderReadingModes.SingleScan, "LS")]
    [InlineData(ServiceOrderReadingModes.DoubleScan, "DL")]
    public void Build_UsesExpectedPrefix(string mode, string prefix)
    {
        var folio = ServiceOrderFolio.Build(mode, new DateTime(2026, 6, 11, 21, 30, 45, DateTimeKind.Utc));
        Assert.StartsWith(prefix, folio);
        Assert.Equal(16, folio.Length);
    }

    [Fact]
    public void Build_InvalidMode_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderFolio.Build("invalid", DateTime.UtcNow));
    }
}
