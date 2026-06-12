using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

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
    public int Quantity { get; set; }
    public string Status { get; set; } = "open";
    public string? Notes { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
