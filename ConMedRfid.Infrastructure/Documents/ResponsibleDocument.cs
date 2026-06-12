using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

public static class ResponsibleAreas
{
    public const string Manufactura = "manufactura";
    public const string Calidad = "calidad";
}

[BsonIgnoreExtraElements]
public sealed class ResponsibleDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Area { get; set; } = ResponsibleAreas.Manufactura;
    public bool IsActive { get; set; } = true;
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
