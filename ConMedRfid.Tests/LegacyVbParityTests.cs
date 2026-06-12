using ConMedRfid.Core.Legacy;
using Xunit;

namespace ConMedRfid.Tests;

public class LegacyVbParityTests
{
    private static readonly (string Part, int Life, int Multiplier, int[] Auth)[] VbReferences =
    [
        ("EMVS353", 35 * 60, 2, [3]),
        ("CTVS353", 35 * 60, 2, [4]),
        ("VL-25", 25 * 60, 2, [11]),
        ("STRYKEVAC", 24 * 60, 4, [10]),
        ("CE_Crtsy", 0, 2, [8, 255]),
        ("6_Min_Test", 6, 2, []),
        ("Courtesy", 0, 2, [255]),
    ];

    [Theory]
    [InlineData("EMVS353", "E00401004F123456", "45B9")]
    [InlineData("VL-25", "E00401004F123456", "45B1")]
    [InlineData("CTVS353", "E004010012345678", "B299")]
    public void CalculateAuthCode_MatchesVbXorMasks(string partNumber, string tagId, string expectedAuth)
    {
        var reference = VbReferences.First(item => item.Part == partNumber);
        var authCode = LegacyTagCodec.CalculateAuthCode(partNumber, tagId, reference.Auth);
        Assert.Equal(expectedAuth, authCode);
    }

    [Fact]
    public void AllSampleReferences_BuildValid48BytePayload()
    {
        foreach (var reference in VbReferences)
        {
            var payload = LegacyTagCodec.BuildPayload(new BuildLegacyTagPayloadInput(
                reference.Part,
                "12345678",
                "240101",
                "E00401004F123456",
                new LegacyTagLifeConfig(reference.Life, reference.Life, reference.Multiplier),
                reference.Auth));

            Assert.Equal(96, payload.PayloadHex.Length);
            Assert.Equal(reference.Part, payload.Decoded.PartNumber);
            Assert.Equal(reference.Life, payload.Decoded.InitialLifeMinutes);
            Assert.Equal(reference.Life, payload.Decoded.RemainingLife1Minutes);
        }
    }
}
