using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class VerificationReportSupervisorTests
{
    [Fact]
    public void ResolveOrderSupervisorName_UsesCreatedByUsername()
    {
        var order = new ServiceOrderDocument { CreatedByUsername = "supervisor" };

        Assert.Equal("supervisor", VerificationReportService.ResolveOrderSupervisorName(order));
    }

    [Fact]
    public void ResolveOrderSupervisorName_ThrowsWhenMissing()
    {
        var order = new ServiceOrderDocument();

        Assert.Throws<InvalidOperationException>(() =>
            VerificationReportService.ResolveOrderSupervisorName(order));
    }
}

public sealed class VerificationReportServiceTests
{
    [Theory]
    [InlineData(VerificationReportStatuses.Generated, true, true, false)]
    [InlineData(VerificationReportStatuses.PrintInterrupted, true, false, false)]
    [InlineData(VerificationReportStatuses.Printed, false, false, true)]
    [InlineData(VerificationReportStatuses.Reprinted, false, false, true)]
    public void GetAvailableActions_MatchesBackendRules(
        string status,
        bool canMarkPrinted,
        bool canMarkPrintInterrupted,
        bool canReprint)
    {
        var actions = VerificationReportService.GetAvailableActions(status);

        Assert.Equal(canMarkPrinted, actions.CanMarkPrinted);
        Assert.Equal(canMarkPrintInterrupted, actions.CanMarkPrintInterrupted);
        Assert.Equal(canReprint, actions.CanReprint);
    }
}
