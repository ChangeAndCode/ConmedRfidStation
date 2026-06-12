using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

[BsonIgnoreExtraElements]
public sealed class Gs1BarcodeFieldsDocument
{
    public string? Ai01 { get; set; }
    public string? Ai10 { get; set; }
    public string? Ai11 { get; set; }
    public string? Ai241 { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class DoubleScanReadDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string ServiceOrderId { get; set; } = string.Empty;
    public string PartConfigId { get; set; } = string.Empty;
    public string? ServiceOrder { get; set; }
    public string PartNumber { get; set; } = string.Empty;
    public string RfidProgram { get; set; } = string.Empty;
    public string FirstBarcodeRaw { get; set; } = string.Empty;
    public string SecondBarcodeRaw { get; set; } = string.Empty;
    public Gs1BarcodeFieldsDocument FirstScanFields { get; set; } = new();
    public Gs1BarcodeFieldsDocument SecondScanFields { get; set; } = new();
    public string Gtin { get; set; } = string.Empty;
    public string Lot { get; set; } = string.Empty;
    public string ManufactureDate { get; set; } = string.Empty;
    public List<string> RulesApplied { get; set; } = [];
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }
    public string InputMethod { get; set; } = "double_scan";
    public string Status { get; set; } = ReadCaptureStatuses.Captured;
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
