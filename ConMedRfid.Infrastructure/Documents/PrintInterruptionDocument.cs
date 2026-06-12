using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

[BsonIgnoreExtraElements]
public sealed class PrintInterruptionDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
