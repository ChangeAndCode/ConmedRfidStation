namespace ConMedRfid.Infrastructure.Services;

public sealed record CaptureReadResult(
    string ReadId,
    string ProgrammingRecordId,
    string Mode,
    string Status);

public sealed record RegisterManualCaptureInput(
    string ServiceOrderId,
    string PartNumber,
    string? Lot = null,
    string? ManufactureDate = null,
    string? RfidProgram = null,
    string? Gtin = null,
    string? RawReference = null,
    string? Notes = null,
    string? CreatedBy = null);

public sealed record RegisterSingleScanCaptureInput(
    string ServiceOrderId,
    string PartNumber,
    string RawScan,
    string? RfidProgram = null,
    string? Notes = null,
    string? CreatedBy = null);

public sealed record RegisterDoubleScanCaptureInput(
    string ServiceOrderId,
    string PartConfigId,
    string FirstBarcodeRaw,
    string SecondBarcodeRaw,
    string? Notes = null,
    string? CreatedBy = null);

public sealed record SingleScanResolveResult(
    string RawScan,
    string Gtin,
    string Lot,
    string ManufactureDate,
    IReadOnlyList<Documents.ServiceOrderDocument> MatchingServiceOrders);

public sealed record DoubleScanPartConfigOption(
    string Id,
    string PartNumber,
    string? Description,
    string? RfidProgram,
    string? ExpectedGtin,
    int? ExpectedLotLength);

public sealed record FirstDoubleScanResolveResult(
    string FirstBarcodeRaw,
    string Gtin,
    IReadOnlyList<DoubleScanPartConfigOption> Options,
    string? AutoSelectedPartConfigId);

public sealed record ResolvedDoubleScanPartConfig(
    string PartConfigId,
    string PartNumber,
    string RfidProgram,
    string ExpectedGtin,
    int ExpectedLotLength);

public sealed record ServiceOrderProgress(
    int ReservedCount,
    int ProgrammedCount,
    int VerifiedCount,
    int RemainingToCapture,
    int RemainingToProgram,
    int RemainingToVerify);
