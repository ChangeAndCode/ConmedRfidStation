using System.Numerics;
using System.Text.RegularExpressions;

namespace ConMedRfid.Core.Legacy;

public sealed record BuildLegacyTagPayloadInput(
    string PartNumber,
    string Lot,
    string DateCode,
    string TagId,
    LegacyTagLifeConfig LifeConfig,
    IReadOnlyList<int>? AuthCodeAdjustments = null);

public sealed record DecodedLegacyTagPayload(
    string AuthCode,
    string PartNumber,
    string PartNumberRaw,
    string Lot,
    string DateCode,
    string DateCodeRaw,
    string FilterReset,
    string PayloadHex,
    int InitialLifeMinutes,
    int RemainingLife1Minutes,
    int RemainingLife2Minutes,
    int LegacyLifeMultiplier,
    string RemainingLifeXor1,
    string RemainingLifeXor2);

public sealed record BuiltLegacyTagPayload(
    string AuthCode,
    string PartNumber,
    string Lot,
    string DateCode,
    string TagId,
    string PayloadHex,
    int InitialLifeMinutes,
    int RemainingLifeMinutes,
    DecodedLegacyTagPayload Decoded);

public static class LegacyTagCodec
{
    private static readonly Regex HexPattern = new("^[0-9A-F]+$", RegexOptions.Compiled);
    private static readonly Regex AsciiPattern = new(@"^[\x20-\x7E]+$", RegexOptions.Compiled);
    private static readonly Regex NumericPattern = new(@"^\d+$", RegexOptions.Compiled);

    public static string CalculateAuthCode(
        string partNumber,
        string tagId,
        IReadOnlyList<int>? authCodeAdjustments = null)
    {
        var normalizedPartNumber = NormalizeAscii(
            partNumber,
            "partNumber",
            LegacyTagLayout.Fields[LegacyTagFieldName.PartNumber].ByteLength);
        var normalizedTagId = NormalizeHex(tagId, "tagId", allowSeparators: true);
        var tempValue = $"{normalizedTagId}0000";
        var crcValue = 65535;

        for (var index = tempValue.Length; index > 0; index -= 2)
        {
            var currentByte = Convert.ToInt32(tempValue[(index - 2)..index], 16);
            crcValue = currentByte ^ crcValue;

            for (var bitIndex = 0; bitIndex < 8; bitIndex++)
            {
                if ((crcValue & 1) == 1)
                {
                    crcValue = (crcValue & 65534) >>> 1;
                    crcValue ^= 33800;
                }
                else
                {
                    crcValue = (crcValue & 65534) >>> 1;
                }
            }
        }

        crcValue ^= 251;

        for (var index = 0; index < 3; index++)
        {
            if ((crcValue & 1) == 1)
            {
                crcValue = (crcValue & 65534) >>> 1;
                crcValue ^= 33800;
            }
            else
            {
                crcValue = (crcValue & 65534) >>> 1;
            }
        }

        crcValue = LegacyTagRules.ApplyAuthCodeAdjustments(crcValue, authCodeAdjustments ?? []);
        return PadHex(crcValue.ToString("X"), LegacyTagLayout.Fields[LegacyTagFieldName.AuthCode].HexLength);
    }

    public static DecodedLegacyTagPayload DecodePayload(string payloadHex, int? lifeMultiplier = null)
    {
        var normalizedPayload = NormalizeHex(payloadHex, "payloadHex");

        if (normalizedPayload.Length != LegacyTagLayout.TotalHexLength)
        {
            throw new InvalidOperationException(
                $"El payload RFID legado debe contener exactamente {LegacyTagLayout.TotalHexLength} caracteres hexadecimales.");
        }

        var authCode = GetFieldHex(normalizedPayload, LegacyTagFieldName.AuthCode);
        var initialLifeHex = GetFieldHex(normalizedPayload, LegacyTagFieldName.InitialLife);
        var remainingLife1Hex = GetFieldHex(normalizedPayload, LegacyTagFieldName.RemainingLife1);
        var remainingLifeXor1 = GetFieldHex(normalizedPayload, LegacyTagFieldName.RemainingLifeXor1);
        var remainingLife2Hex = GetFieldHex(normalizedPayload, LegacyTagFieldName.RemainingLife2);
        var remainingLifeXor2 = GetFieldHex(normalizedPayload, LegacyTagFieldName.RemainingLifeXor2);
        var partNumberRaw = DecodeAsciiFromHex(GetFieldHex(normalizedPayload, LegacyTagFieldName.PartNumber));
        var partNumber = partNumberRaw.TrimEnd();
        var lotHex = GetFieldHex(normalizedPayload, LegacyTagFieldName.Lot);
        var dateCodeRaw = DecodeAsciiFromHex(GetFieldHex(normalizedPayload, LegacyTagFieldName.DateCode));
        var dateCode = dateCodeRaw.TrimEnd();
        var filterReset = DecodeAsciiFromHex(GetFieldHex(normalizedPayload, LegacyTagFieldName.FilterReset)).TrimEnd();
        var resolvedLifeMultiplier = lifeMultiplier ?? 2;
        var initialLifeEncoded = DecodeMirroredWord(initialLifeHex);
        var remainingLife1Encoded = DecodeMirroredWord(remainingLife1Hex);
        var remainingLife2Encoded = DecodeMirroredWord(remainingLife2Hex);

        return new DecodedLegacyTagPayload(
            authCode,
            partNumber,
            partNumberRaw,
            BigInteger.Parse(lotHex, System.Globalization.NumberStyles.HexNumber).ToString(),
            dateCode,
            dateCodeRaw,
            filterReset,
            normalizedPayload,
            initialLifeEncoded / resolvedLifeMultiplier,
            remainingLife1Encoded / resolvedLifeMultiplier,
            remainingLife2Encoded / resolvedLifeMultiplier,
            resolvedLifeMultiplier,
            remainingLifeXor1,
            remainingLifeXor2);
    }

    public static BuiltLegacyTagPayload BuildPayload(BuildLegacyTagPayloadInput input)
    {
        var partNumber = NormalizeAscii(
            input.PartNumber,
            "partNumber",
            LegacyTagLayout.Fields[LegacyTagFieldName.PartNumber].ByteLength);
        var lot = NormalizeLot(input.Lot);
        var dateCode = NormalizeAscii(
            input.DateCode,
            "dateCode",
            LegacyTagLayout.Fields[LegacyTagFieldName.DateCode].ByteLength);
        var tagId = NormalizeHex(input.TagId, "tagId", allowSeparators: true);
        var authCode = CalculateAuthCode(partNumber, tagId, input.AuthCodeAdjustments);
        var lifeConfig = input.LifeConfig;
        var initialLifeEncoded = lifeConfig.InitialLifeMinutes * lifeConfig.Multiplier;
        var remainingLifeEncoded = lifeConfig.RemainingLifeMinutes * lifeConfig.Multiplier;
        var initialLifeHex = EncodeMirroredWord(initialLifeEncoded);
        var remainingLifeHex = EncodeMirroredWord(remainingLifeEncoded);
        var remainingLifeXorHex = EncodeRemainingLifeXor(remainingLifeHex);

        var payloadHex = string.Concat(Enumerable.Repeat(LegacyTagLayout.DefaultHexByte, LegacyTagLayout.TotalBytes));
        payloadHex = ReplaceFieldHex(payloadHex, LegacyTagFieldName.AuthCode, authCode);
        payloadHex = ReplaceFieldHex(payloadHex, LegacyTagFieldName.InitialLife, initialLifeHex);
        payloadHex = ReplaceFieldHex(payloadHex, LegacyTagFieldName.RemainingLife1, remainingLifeHex);
        payloadHex = ReplaceFieldHex(payloadHex, LegacyTagFieldName.RemainingLifeXor1, remainingLifeXorHex);
        payloadHex = ReplaceFieldHex(payloadHex, LegacyTagFieldName.RemainingLife2, remainingLifeHex);
        payloadHex = ReplaceFieldHex(payloadHex, LegacyTagFieldName.RemainingLifeXor2, remainingLifeXorHex);
        payloadHex = ReplaceFieldHex(payloadHex, LegacyTagFieldName.PartNumber, EncodeAsciiToHex(partNumber));
        payloadHex = ReplaceFieldHex(
            payloadHex,
            LegacyTagFieldName.Lot,
            PadHex(BigInteger.Parse(lot).ToString("X"), LegacyTagLayout.Fields[LegacyTagFieldName.Lot].HexLength));
        payloadHex = ReplaceFieldHex(payloadHex, LegacyTagFieldName.DateCode, EncodeAsciiToHex(dateCode));
        payloadHex = ReplaceFieldHex(
            payloadHex,
            LegacyTagFieldName.FilterReset,
            EncodeAsciiToHex(LegacyTagLayout.DefaultFilterReset));

        var decoded = DecodePayload(payloadHex, lifeConfig.Multiplier);

        return new BuiltLegacyTagPayload(
            authCode,
            partNumber,
            lot,
            dateCode,
            tagId,
            payloadHex,
            lifeConfig.InitialLifeMinutes,
            lifeConfig.RemainingLifeMinutes,
            decoded);
    }

    private static string BuildEmptyPayloadHex() =>
        string.Concat(Enumerable.Repeat(LegacyTagLayout.DefaultHexByte, LegacyTagLayout.TotalBytes));

    private static string PadHex(string value, int length) =>
        value.PadLeft(length, '0').ToUpperInvariant();

    private static string NormalizeHex(string value, string fieldName, bool allowSeparators = false)
    {
        var normalized = allowSeparators
            ? value.Replace(" ", string.Empty, StringComparison.Ordinal)
                .Replace(":", string.Empty, StringComparison.Ordinal)
                .Replace("-", string.Empty, StringComparison.Ordinal)
                .ToUpperInvariant()
            : value.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();

        if (normalized.Length == 0 || normalized.Length % 2 != 0 || !HexPattern.IsMatch(normalized))
        {
            throw new InvalidOperationException($"El campo {fieldName} debe ser una cadena hexadecimal valida.");
        }

        return normalized;
    }

    private static string NormalizeAscii(string value, string fieldName, int maxLength)
    {
        var normalized = value.Trim();

        if (normalized.Length == 0)
        {
            throw new InvalidOperationException($"El campo {fieldName} es obligatorio.");
        }

        if (!AsciiPattern.IsMatch(normalized))
        {
            throw new InvalidOperationException($"El campo {fieldName} solo permite caracteres ASCII imprimibles.");
        }

        if (normalized.Length > maxLength)
        {
            throw new InvalidOperationException($"El campo {fieldName} no puede exceder {maxLength} caracteres.");
        }

        return normalized;
    }

    private static string NormalizeLot(string value)
    {
        var normalized = value.Trim();

        if (!NumericPattern.IsMatch(normalized))
        {
            throw new InvalidOperationException("El campo lot debe contener solo digitos para el layout RFID legado.");
        }

        var lotValue = BigInteger.Parse(normalized);
        var maxLegacyLotValue = new BigInteger(ulong.MaxValue);

        if (lotValue > maxLegacyLotValue)
        {
            throw new InvalidOperationException("El campo lot excede la capacidad de 8 bytes del layout RFID legado.");
        }

        return lotValue.ToString();
    }

    private static string EncodeAsciiToHex(string value) =>
        string.Concat(value.Select(character =>
            ((int)character).ToString("X2")));

    private static string DecodeAsciiFromHex(string value)
    {
        var decoded = string.Empty;

        for (var index = 0; index < value.Length; index += 2)
        {
            decoded += (char)Convert.ToInt32(value.Substring(index, 2), 16);
        }

        return decoded;
    }

    private static string EncodeMirroredWord(int value)
    {
        var hexValue = PadHex(value.ToString("X"), 4);
        return $"{hexValue[2..]}{hexValue[..2]}";
    }

    private static int DecodeMirroredWord(string value) =>
        Convert.ToInt32($"{value[2..]}{value[..2]}", 16);

    private static string EncodeRemainingLifeXor(string mirroredWordHex) =>
        PadHex((Convert.ToInt32(mirroredWordHex, 16) ^ 0xFFFF).ToString("X"), 4);

    private static string ReplaceFieldHex(string payloadHex, LegacyTagFieldName fieldName, string fieldHex)
    {
        var field = LegacyTagLayout.Fields[fieldName];
        var normalizedHex = fieldHex.ToUpperInvariant();

        if (normalizedHex.Length > field.HexLength)
        {
            throw new InvalidOperationException(
                $"El campo {fieldName} excede la longitud permitida en el layout RFID legado.");
        }

        return string.Concat(
            payloadHex.AsSpan(0, field.HexStart),
            normalizedHex,
            payloadHex.AsSpan(field.HexStart + normalizedHex.Length));
    }

    private static string GetFieldHex(string payloadHex, LegacyTagFieldName fieldName)
    {
        var field = LegacyTagLayout.Fields[fieldName];
        return payloadHex.Substring(field.HexStart, field.HexLength);
    }
}
