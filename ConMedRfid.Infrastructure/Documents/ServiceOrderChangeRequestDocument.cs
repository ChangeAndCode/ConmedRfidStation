using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

public static class ServiceOrderChangeRequestTypes
{
    public const string MissingProduct = "missing_product";
    public const string ExtraProduct = "extra_product";
}

public static class ServiceOrderChangeRequestStatuses
{
    public const string Pending = "pending";
    public const string Resolved = "resolved";
}

[BsonIgnoreExtraElements]
public sealed class ServiceOrderChangeRequestDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string ServiceOrderId { get; set; } = string.Empty;
    public string ServiceOrderFolio { get; set; } = string.Empty;
    public string RequestType { get; set; } = string.Empty;
    public string Status { get; set; } = ServiceOrderChangeRequestStatuses.Pending;
    public string? ResolutionNotes { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? ResolvedByUserId { get; set; }
    public string? ResolvedByUsername { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
