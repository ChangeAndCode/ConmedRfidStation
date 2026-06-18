using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConMedRfid.Infrastructure.Documents;

public static class VerificationReportStatuses
{
    public const string Generated = "generated";
    public const string PrintInterrupted = "print_interrupted";
    public const string Printed = "printed";
    public const string Reprinted = "reprinted";
}

public static class VerificationReportHistoryEventTypes
{
    public const string Generated = "generated";
    public const string PrintInterrupted = "print_interrupted";
    public const string Printed = "printed";
    public const string Reprinted = "reprinted";
}

[BsonIgnoreExtraElements]
public sealed class VerificationReportRowDocument
{
    public string ProgrammingRecordId { get; set; } = string.Empty;
    public string LabelSerial { get; set; } = string.Empty;
    public DateTime ProgrammedAt { get; set; }
    public DateTime VerifiedAt { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class VerificationReportHistoryEventDocument
{
    public string Type { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
    public string? PerformedByUserId { get; set; }
    public string? PerformedByUsername { get; set; }
    public string? InterruptionTitle { get; set; }
    public string? Notes { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class VerificationReportDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string ServiceOrderId { get; set; } = string.Empty;
    public string ServiceOrderFolio { get; set; } = string.Empty;
    public string ServiceOrderReadingMode { get; set; } = "manual";
    public int Quantity { get; set; }
    public string PartNumber { get; set; } = string.Empty;
    public string Lot { get; set; } = string.Empty;
    public string ManufactureDate { get; set; } = string.Empty;
    public string ManufacturingRepresentativeName { get; set; } = string.Empty;
    public string QualityRepresentativeName { get; set; } = string.Empty;
    public List<VerificationReportRowDocument> Rows { get; set; } = [];
    public string Status { get; set; } = VerificationReportStatuses.Generated;
    public List<VerificationReportHistoryEventDocument> History { get; set; } = [];
    public string? GeneratedByUserId { get; set; }
    public string? GeneratedByUsername { get; set; }
    public DateTime? LastPrintedAt { get; set; }
    public DateTime? LastPrintInterruptedAt { get; set; }
    public DateTime? LastReprintedAt { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
