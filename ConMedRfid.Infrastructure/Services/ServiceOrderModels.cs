using ConMedRfid.Infrastructure.Documents;

namespace ConMedRfid.Infrastructure.Services;

public sealed record ServiceOrderListFilters(
    string? Folio = null,
    string? Status = null,
    string? ReadingMode = null,
    string? PartNumber = null,
    string? Gtin = null);

public sealed record CreateServiceOrderInput(
    string ReadingMode,
    int Quantity,
    string? PartNumber,
    string? Gtin,
    string? RfidProgram,
    string? Notes,
    string? ExpectedLot = null,
    string? ExpectedManufactureDate = null);

public sealed record UpdateServiceOrderInput(
    int? Quantity,
    string? Notes,
    string? Status);

public sealed record ResolvedServiceOrderCatalog(
    string ReadingMode,
    string? PartNumber,
    string? Gtin,
    string? RfidProgram);

public sealed record ResolveChangeRequestInput(
    int? Quantity,
    string? Notes,
    string Status,
    string? ResolutionNotes,
    string? ReadingMode,
    string? PartNumber,
    string? Gtin,
    string? RfidProgram);

public sealed record ServiceOrderWithProgress(
    ServiceOrderDocument Order,
    ServiceOrderProgress Progress);

public sealed class ServiceOrderProgrammingOption
{
    public required ServiceOrderDocument Order { get; init; }
    public required ServiceOrderProgress Progress { get; init; }
    public string Folio => $"{Order.Folio} ({Progress.RemainingToCapture} cap)";
}
