using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

[BsonIgnoreExtraElements]
public sealed class PartConfigDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string ReadingMode { get; set; } = "manual";
    public string? RfidProgram { get; set; }
    public bool UsesLegacyRfidPayload { get; set; }
    public string? LegacyRfidPartNumber { get; set; }
    public int? InitialFilterLifeMinutes { get; set; }
    public int? RemainingFilterLifeMinutes { get; set; }
    public int? LifeMultiplier { get; set; }
    public List<int>? AuthCodeAdjustments { get; set; }
    public string? ExpectedGtin { get; set; }
    public int? ExpectedLotLength { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
