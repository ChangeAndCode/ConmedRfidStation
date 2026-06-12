using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

public static class ProgrammingRecordStatuses
{
    public const string Captured = "captured";
    public const string Programmed = "programmed";
    public const string Verified = "verified";
}

public static class ProgrammingRecordModes
{
    public const string Manual = "manual";
    public const string SingleScan = "single_scan";
    public const string DoubleScan = "double_scan";
}

public static class ProgrammingRecordSourceTypes
{
    public const string ManualRead = "manual_read";
    public const string SingleScanRead = "single_scan_read";
    public const string DoubleScanRead = "double_scan_read";
}

public static class ProgrammingConnectionMethods
{
    public const string SerialPort = "serial_port";
}

[BsonIgnoreExtraElements]
public sealed class ProgrammingConnectionDocument
{
    public string Method { get; set; } = "serial_port";
    public string? DeviceId { get; set; }
    public string? DeviceName { get; set; }
    public string? SerialPortPath { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class ProgrammingRfidDocument
{
    public string AuthCode { get; set; } = string.Empty;
    public string BackendPartNumber { get; set; } = string.Empty;
    public string LegacyRfidPartNumber { get; set; } = string.Empty;
    public string PayloadHex { get; set; } = string.Empty;
    public int TagByteLength { get; set; } = 48;
    public string TagId { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public sealed class ProgrammingRawSourceDocument
{
    public string? RawReference { get; set; }
    public string? RawScan { get; set; }
    public string? FirstBarcodeRaw { get; set; }
    public string? SecondBarcodeRaw { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class ProgrammingVerificationRfidPayloadDocument
{
    public string PartNumber { get; set; } = string.Empty;
    public string RawPartNumber { get; set; } = string.Empty;
    public string Lot { get; set; } = string.Empty;
    public string ManufactureDate { get; set; } = string.Empty;
    public string TagId { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public sealed class ProgrammingVerificationDocument
{
    public string? RawReference { get; set; }
    public string? RawScan { get; set; }
    public string? FirstBarcodeRaw { get; set; }
    public string? SecondBarcodeRaw { get; set; }
    public string? TagId { get; set; }
    public string? RfidPayloadText { get; set; }
    public ProgrammingVerificationRfidPayloadDocument? RfidPayload { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class ProgrammingExecutionDocument
{
    public ProgrammingConnectionDocument Connection { get; set; } = new();
    public string? Notes { get; set; }
    public string? ProgrammedBy { get; set; }
    public ProgrammingRfidDocument Rfid { get; set; } = new();
}

[BsonIgnoreExtraElements]
public sealed class ProgrammingRecordDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Mode { get; set; } = "manual";
    public string SourceType { get; set; } = "manual_read";
    public string SourceReadId { get; set; } = string.Empty;
    public string? ServiceOrderId { get; set; }
    public string? ServiceOrderFolio { get; set; }
    public string? PartConfigId { get; set; }
    public string PartNumber { get; set; } = string.Empty;
    public string? RfidProgram { get; set; }
    public string? Gtin { get; set; }
    public string? Lot { get; set; }
    public string? ManufactureDate { get; set; }
    public ProgrammingRawSourceDocument RawSourceData { get; set; } = new();
    public ProgrammingVerificationDocument? VerificationData { get; set; }
    public string? VerificationMatchedBy { get; set; }
    public string? VerificationNotes { get; set; }
    public string Status { get; set; } = ProgrammingRecordStatuses.Captured;
    public DateTime? ProgrammedAt { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public ProgrammingExecutionDocument? ProgrammingData { get; set; }
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
