using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

public static class ProgrammingRecordStatuses
{
    public const string Captured = "captured";
    public const string Programmed = "programmed";
    public const string Verified = "verified";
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
public sealed class ProgrammingExecutionDocument
{
    public ProgrammingConnectionDocument Connection { get; set; } = new();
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
    public string Status { get; set; } = ProgrammingRecordStatuses.Captured;
    public DateTime? ProgrammedAt { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public ProgrammingExecutionDocument? ProgrammingData { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
