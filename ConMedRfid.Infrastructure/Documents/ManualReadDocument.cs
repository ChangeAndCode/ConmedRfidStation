using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

public static class ReadCaptureStatuses
{
    public const string Captured = "captured";
    public const string Programmed = "programmed";
    public const string Verified = "verified";
}

[BsonIgnoreExtraElements]
public sealed class ManualReadDocument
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
    public string? RawReference { get; set; }
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }
    public string InputMethod { get; set; } = "manual";
    public string Status { get; set; } = ReadCaptureStatuses.Captured;
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
