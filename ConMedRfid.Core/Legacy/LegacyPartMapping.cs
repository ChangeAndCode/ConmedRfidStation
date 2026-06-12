namespace ConMedRfid.Core.Legacy;

public sealed record LegacyPartMappingInput(
    string BackendPartNumber,
    bool UsesLegacyRfidPayload,
    string? LegacyRfidPartNumber,
    string? PartConfigId = null,
    string? ReadingMode = null);

public sealed record ResolvedLegacyPartMapping(
    string BackendPartNumber,
    string LegacyRfidPartNumber,
    string? PartConfigId,
    string? ReadingMode);

public static class LegacyPartMapping
{
    public static ResolvedLegacyPartMapping Resolve(LegacyPartMappingInput input)
    {
        if (!input.UsesLegacyRfidPayload)
        {
            throw new InvalidOperationException("El numero de parte no esta habilitado para payload RFID legado.");
        }

        var legacyPartNumber = input.LegacyRfidPartNumber?.Trim();

        if (string.IsNullOrWhiteSpace(legacyPartNumber))
        {
            throw new InvalidOperationException("El numero de parte no tiene legacyRfidPartNumber configurado.");
        }

        return new ResolvedLegacyPartMapping(
            input.BackendPartNumber.Trim(),
            legacyPartNumber,
            input.PartConfigId,
            input.ReadingMode);
    }
}
