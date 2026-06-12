using ConMedRfid.Core.Rfid;

namespace ConMedRfid.Core.Legacy;

public sealed record TagProgrammingSessionValues(
    string BackendPartNumber,
    string LegacyRfidPartNumber,
    string Lot,
    string DateCode,
    string AuthCode,
    int InitialLifeMinutes,
    int RemainingLifeMinutes,
    int LifeMultiplier,
    string PayloadHex);

public sealed class TagProgrammingService
{
    private readonly RfidSerialService _rfid;

    public TagProgrammingService(RfidSerialService rfid)
    {
        _rfid = rfid;
    }

    public BuiltLegacyTagPayload BuildPayload(
        string legacyRfidPartNumber,
        string lot,
        string dateCode,
        string tagId,
        LegacyTagLifeConfig lifeConfig,
        IReadOnlyList<int> authCodeAdjustments) =>
        LegacyTagCodec.BuildPayload(new BuildLegacyTagPayloadInput(
            legacyRfidPartNumber,
            lot,
            dateCode,
            tagId,
            lifeConfig,
            authCodeAdjustments));

    public TagProgrammingSessionValues PrepareProgrammingSession(
        ResolvedLegacyPartMapping mapping,
        LegacyTagLifeConfig lifeConfig,
        IReadOnlyList<int> authCodeAdjustments,
        string lot,
        string dateCode,
        string tagId)
    {
        var builtPayload = BuildPayload(
            mapping.LegacyRfidPartNumber,
            lot,
            dateCode,
            tagId,
            lifeConfig,
            authCodeAdjustments);

        return new TagProgrammingSessionValues(
            mapping.BackendPartNumber,
            mapping.LegacyRfidPartNumber,
            builtPayload.Lot,
            builtPayload.DateCode,
            builtPayload.AuthCode,
            builtPayload.InitialLifeMinutes,
            builtPayload.RemainingLifeMinutes,
            lifeConfig.Multiplier,
            builtPayload.PayloadHex);
    }

    public void WritePreparedPayload(string tagId, string payloadHex)
    {
        _rfid.WriteTagData(tagId, payloadHex);
    }

    public LegacyVerificationResult VerifyWriteStation(
        TagProgrammingSessionValues expected,
        string payloadHex)
    {
        var decoded = LegacyTagCodec.DecodePayload(payloadHex, expected.LifeMultiplier);

        return LegacyTagVerification.VerifyWriteStation(
            new WriteStationExpectedValues(
                expected.LegacyRfidPartNumber,
                expected.Lot,
                expected.AuthCode,
                expected.DateCode,
                expected.InitialLifeMinutes,
                expected.RemainingLifeMinutes),
            decoded);
    }

    public LegacyVerificationResult VerifyReadStation(
        string legacyRfidPartNumber,
        LegacyTagLifeConfig lifeConfig,
        string payloadHex)
    {
        var decoded = LegacyTagCodec.DecodePayload(payloadHex, lifeConfig.Multiplier);
        return LegacyTagVerification.VerifyReadStation(legacyRfidPartNumber, lifeConfig, decoded);
    }
}
