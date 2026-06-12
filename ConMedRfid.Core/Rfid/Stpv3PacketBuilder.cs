namespace ConMedRfid.Core.Rfid;

internal static class Stpv3PacketBuilder
{
    private const string StartByte = "02";
    private const string TagType = "0110";
    private const string SelectTagPacket = "020008002001010000F81A";
    private const string ReadFlags = "0060";
    private const string ReadCmd = "0102";
    private const string WriteFlags = "0860";
    private const string WriteCmd = "0103";
    private const string StartAddr = "0000";
    private const string NumBlocks = "000C";
    private const string WriteDataLen = "0030";
    private const int CrcByteLength = 2;
    public const int LegacyPayloadHexLength = 96;

    public static byte[] BuildSelectTagPacket() => HexToBytes(SelectTagPacket);

    public static byte[] BuildReadTagDataPacket(string tagId)
    {
        var normalizedTagId = NormalizeHex(tagId);
        var tagLength = ((normalizedTagId.Length / 2) & 0xFF).ToString("X2");

        return BuildPacketFromCore(
            ReadFlags,
            ReadCmd,
            TagType,
            tagLength,
            normalizedTagId,
            StartAddr,
            NumBlocks);
    }

    public static byte[] BuildWriteTagDataPacket(string tagId, string payloadHex)
    {
        var normalizedTagId = NormalizeHex(tagId);
        var normalizedPayload = NormalizeHex(payloadHex);

        if (normalizedPayload.Length != LegacyPayloadHexLength)
        {
            throw new ArgumentException(
                $"El payload debe tener {LegacyPayloadHexLength} caracteres hex ({LegacyPayloadHexLength / 2} bytes).",
                nameof(payloadHex));
        }

        var tagIdLen = ((normalizedTagId.Length / 2) & 0xFF).ToString("X2");

        return BuildPacketFromCore(
            WriteFlags,
            WriteCmd,
            TagType,
            tagIdLen,
            normalizedTagId,
            StartAddr,
            NumBlocks,
            WriteDataLen,
            normalizedPayload);
    }

    private static byte[] BuildPacketFromCore(params string[] coreFields)
    {
        var core = string.Concat(coreFields);
        var messageLength = ((core.Length / 2) + CrcByteLength).ToString("X4");
        var packetCore = messageLength + core;
        var crc = Stpv3Crc.Calculate(packetCore);
        return HexToBytes($"{StartByte}{packetCore}{crc}");
    }

    private static string NormalizeHex(string value)
    {
        var normalized = value.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace(":", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Trim()
            .ToUpperInvariant();

        if (normalized.Length == 0 || normalized.Length % 2 != 0)
        {
            throw new ArgumentException("La cadena hexadecimal no es valida.", nameof(value));
        }

        return normalized;
    }

    private static byte[] HexToBytes(string hex)
    {
        var normalized = hex.Replace(" ", string.Empty, StringComparison.Ordinal);
        var bytes = new byte[normalized.Length / 2];

        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = Convert.ToByte(normalized.Substring(i * 2, 2), 16);
        }

        return bytes;
    }
}
