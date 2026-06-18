using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

public static class ServiceOrderStatuses
{
    public const string Open = "open";
    public const string Paused = "paused";
    public const string Blocked = "blocked";
    public const string Closed = "closed";
}

public static class ServiceOrderReadingModes
{
    public const string Manual = "manual";
    public const string SingleScan = "single_scan";
    public const string DoubleScan = "double_scan";
}

[BsonIgnoreExtraElements]
public sealed class ServiceOrderDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Folio { get; set; } = string.Empty;
    public string ReadingMode { get; set; } = "manual";
    public string? PartNumber { get; set; }
    public string? Gtin { get; set; }
    public string? RfidProgram { get; set; }
    public string? ExpectedLot { get; set; }
    public string? ExpectedManufactureDate { get; set; }
    public int Quantity { get; set; }
    public string Status { get; set; } = ServiceOrderStatuses.Open;
    public string? Notes { get; set; }
    public List<string>? AllowedValidationCodes { get; set; }
    public string? CreatedByUserId { get; set; }
    public string? CreatedByUsername { get; set; }
    public string? UpdatedByUserId { get; set; }
    public string? UpdatedByUsername { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
