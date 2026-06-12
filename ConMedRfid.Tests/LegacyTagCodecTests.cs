using ConMedRfid.Core.Legacy;
using Xunit;

namespace ConMedRfid.Tests;

public class LegacyTagCodecTests
{
    private static readonly LegacyTagLifeConfig Emvs353Life = new(35 * 60, 35 * 60, 2);
    private static readonly LegacyTagLifeConfig StrykevacLife = new(24 * 60, 24 * 60, 4);
    private static readonly int[] Emvs353Auth = [3];
    private static readonly int[] StrykevacAuth = [10];

    [Fact]
    public void CalculateAuthCode_PreservesKnownEmvs353Result()
    {
        var authCode = LegacyTagCodec.CalculateAuthCode("EMVS353", "E00401004F123456", Emvs353Auth);
        Assert.Equal("45B9", authCode);
    }

    [Fact]
    public void CalculateAuthCode_AcceptsTagIdWithSeparators()
    {
        var authCode = LegacyTagCodec.CalculateAuthCode("EMVS353", "E0:04:01:00:4F:12:34:56", Emvs353Auth);
        Assert.Equal("45B9", authCode);
    }

    [Fact]
    public void BuildPayload_PreservesKnownLegacyLayout()
    {
        var payload = LegacyTagCodec.BuildPayload(new BuildLegacyTagPayloadInput(
            "EMVS353",
            "12345678",
            "240101",
            "E00401004F123456",
            Emvs353Life,
            Emvs353Auth));

        Assert.Equal(
            "45B96810681097EF681097EF454D56533335332020200000000000BC614E323430313031202020203030303030303030",
            payload.PayloadHex);
        Assert.Equal("EMVS353", payload.Decoded.PartNumber);
        Assert.Equal("12345678", payload.Decoded.Lot);
        Assert.Equal("240101", payload.Decoded.DateCode);
        Assert.Equal("00000000", payload.Decoded.FilterReset);
        Assert.Equal(35 * 60, payload.Decoded.InitialLifeMinutes);
        Assert.Equal(35 * 60, payload.Decoded.RemainingLife1Minutes);
    }

    [Fact]
    public void DecodePayload_RoundtripMatchesBuiltPayload()
    {
        var builtPayload = LegacyTagCodec.BuildPayload(new BuildLegacyTagPayloadInput(
            "STRYKEVAC",
            "42",
            "250101",
            "E004010012345678",
            StrykevacLife,
            StrykevacAuth));
        var decoded = LegacyTagCodec.DecodePayload(builtPayload.PayloadHex, StrykevacLife.Multiplier);

        Assert.Equal("B297", decoded.AuthCode);
        Assert.Equal("STRYKEVAC", decoded.PartNumber);
        Assert.Equal("42", decoded.Lot);
        Assert.Equal("250101", decoded.DateCode);
        Assert.Equal(24 * 60, decoded.InitialLifeMinutes);
        Assert.Equal(24 * 60, decoded.RemainingLife1Minutes);
        Assert.Equal("7FE9", decoded.RemainingLifeXor1);
        Assert.Equal("7FE9", decoded.RemainingLifeXor2);
    }
}
