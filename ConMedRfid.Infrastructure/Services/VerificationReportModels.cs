using ConMedRfid.Infrastructure.Documents;

namespace ConMedRfid.Infrastructure.Services;

public static class VerificationReportActionSources
{
    public const string AuthenticatedDashboard = "authenticated-dashboard";
    public const string PublicStation = "public-station";
}

public sealed record VerificationReportAvailableActions(
    bool CanMarkPrinted,
    bool CanMarkPrintInterrupted,
    bool CanReprint);

public sealed record VerificationReportSummary(
    bool Exists,
    bool CanGenerate,
    string? ReportId,
    string? Status,
    VerificationReportAvailableActions? AvailableActions);

public sealed record CreateVerificationReportInput(
    string ServiceOrderId,
    string? ManufacturingRepresentativeName = null,
    string? QualityRepresentativeName = null,
    AuthActor? Actor = null);

public sealed record UpdateVerificationReportStatusInput(
    string VerificationReportId,
    string? PrintInterruptionId = null,
    string? Notes = null,
    AuthActor? Actor = null,
    string Source = VerificationReportActionSources.AuthenticatedDashboard);

public sealed record VerificationReportListFilters(
    string? ServiceOrderId = null,
    string? ServiceOrderFolio = null,
    string? Status = null,
    string? PartNumber = null,
    DateOnly? CreatedOn = null,
    DateOnly? CreatedFrom = null,
    DateOnly? CreatedTo = null,
    string? Shift = null);

public sealed record ServiceOrderReportEligibility(
    ServiceOrderDocument Order,
    ServiceOrderProgress Progress,
    VerificationReportDocument? ExistingReport);

public sealed record ResolvedReportRepresentativeNames(
    string ManufacturingRepresentativeName,
    string QualityRepresentativeName);
