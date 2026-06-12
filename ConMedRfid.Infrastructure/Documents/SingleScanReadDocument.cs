using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

[BsonIgnoreExtraElements]
public sealed class SingleScanReadDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string? ServiceOrderId { get; set; }
    public string? ServiceOrder { get; set; }
    public string PartNumber { get; set; } = string.Empty;
    public string? RfidProgram { get; set; }
    public string? Gtin { get; set; }
    public string? Lot { get; set; }
    public string? ManufactureDate { get; set; }
    public string RawScan { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }
    public string InputMethod { get; set; } = "single_scan";
    public string Status { get; set; } = ReadCaptureStatuses.Captured;
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
