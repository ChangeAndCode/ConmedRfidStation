namespace ConMedRfid.Core.Gs1;

public sealed record Gs1Fields(
    string? Ai01 = null,
    string? Ai10 = null,
    string? Ai11 = null,
    string? Ai241 = null);

public sealed record ParsedGs1Barcode(
    string Raw,
    string NormalizedRaw,
    Gs1Fields Fields);

public sealed record DoubleScanValidationConfig(
    string ExpectedGtin,
    int ExpectedLotLength);

public sealed record SingleScanValidationConfig(
    string? ExpectedGtin = null,
    int? ExpectedLotLength = null);

public sealed record FirstScanParseResult(
    string FirstBarcodeRaw,
    Gs1Fields FirstScanFields,
    string Gtin);

public sealed record SingleScanParseResult(
    string RawScan,
    Gs1Fields ScanFields,
    string Gtin,
    string Lot,
    string ManufactureDate,
    IReadOnlyList<string> RulesApplied);

public sealed record DoubleScanParseResult(
    string FirstBarcodeRaw,
    string SecondBarcodeRaw,
    Gs1Fields FirstScanFields,
    Gs1Fields SecondScanFields,
    string Gtin,
    string Lot,
    string ManufactureDate,
    IReadOnlyList<string> RulesApplied);

public sealed record DoubleScanVerificationParseResult(
    string FirstBarcodeRaw,
    string SecondBarcodeRaw,
    Gs1Fields FirstScanFields,
    Gs1Fields SecondScanFields,
    string Gtin,
    string Lot,
    string ManufactureDate,
    IReadOnlyList<string> RulesApplied);
