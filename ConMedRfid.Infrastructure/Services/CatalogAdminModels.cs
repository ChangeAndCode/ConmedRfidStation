namespace ConMedRfid.Infrastructure.Services;

public sealed record PartConfigMutationInput(
    string PartNumber,
    string? Description,
    string ReadingMode,
    string? RfidProgram,
    string? ExpectedGtin,
    int? ExpectedLotLength,
    bool IsActive);

public sealed record GtinMutationInput(string Value, bool IsActive);

public sealed record RfidProgramMutationInput(string Value, bool IsActive);

public sealed record ResponsibleMutationInput(string Name, string Area);

public sealed record ReportResponsiblesSettings(
    bool IsConfigured,
    string ManufacturingRepresentativeName,
    string QualityRepresentativeName);

public sealed record PartConfigListFilters(
    string? ReadingMode = null,
    bool? IsActive = null,
    string? PartNumber = null);
