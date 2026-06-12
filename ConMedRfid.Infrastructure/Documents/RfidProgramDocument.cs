using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

[BsonIgnoreExtraElements]
public sealed class RfidProgramDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
