using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class DailyOperationReportBuilderTests
{
    [Fact]
    public void BuildPartSummaries_GroupsByPartNumber()
    {
        var reports = new[]
        {
            BuildReport("LS1", "C32-25-001", 2),
            BuildReport("LS2", "C32-25-001", 1),
            BuildReport("LS3", "EMVS353", 4),
        };

        var summaries = DailyOperationReportBuilder.BuildPartSummaries(reports);

        Assert.Equal(2, summaries.Count);
        Assert.Equal(3, summaries.First(summary => summary.PartNumber == "C32-25-001").TotalQuantity);
        Assert.Equal(2, summaries.First(summary => summary.PartNumber == "C32-25-001").OrderCount);
        Assert.Equal(4, summaries.First(summary => summary.PartNumber == "EMVS353").TotalQuantity);
    }

    private static VerificationReportDocument BuildReport(string folio, string partNumber, int quantity) =>
        new()
        {
            ServiceOrderFolio = folio,
            PartNumber = partNumber,
            Lot = "LOT1",
            ManufactureDate = "220901",
            Quantity = quantity,
            Status = VerificationReportStatuses.Printed,
            GeneratedByUsername = "supervisor",
            CreatedAt = DateTime.UtcNow,
        };
}
