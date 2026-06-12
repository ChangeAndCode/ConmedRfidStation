namespace ConMedRfid.Core.Legacy;

public static class LegacyTagLayout
{
    public const int TotalBytes = 48;
    public const int TotalHexLength = TotalBytes * 2;
    public const string DefaultHexByte = "20";
    public const string DefaultFilterReset = "00000000";

    public static readonly IReadOnlyDictionary<LegacyTagFieldName, LegacyTagFieldDefinition> Fields =
        new Dictionary<LegacyTagFieldName, LegacyTagFieldDefinition>
        {
            [LegacyTagFieldName.AuthCode] = new(0, 2),
            [LegacyTagFieldName.InitialLife] = new(2, 2),
            [LegacyTagFieldName.RemainingLife1] = new(4, 2),
            [LegacyTagFieldName.RemainingLifeXor1] = new(6, 2),
            [LegacyTagFieldName.RemainingLife2] = new(8, 2),
            [LegacyTagFieldName.RemainingLifeXor2] = new(10, 2),
            [LegacyTagFieldName.PartNumber] = new(12, 10),
            [LegacyTagFieldName.Lot] = new(22, 8),
            [LegacyTagFieldName.DateCode] = new(30, 8),
            [LegacyTagFieldName.Reserved] = new(38, 2),
            [LegacyTagFieldName.FilterReset] = new(40, 8),
        };
}

public enum LegacyTagFieldName
{
    AuthCode,
    InitialLife,
    RemainingLife1,
    RemainingLifeXor1,
    RemainingLife2,
    RemainingLifeXor2,
    PartNumber,
    Lot,
    DateCode,
    Reserved,
    FilterReset,
}

public sealed record LegacyTagFieldDefinition(int ByteStart, int ByteLength)
{
    public int HexStart => ByteStart * 2;
    public int HexLength => ByteLength * 2;
}
