using System.Text.RegularExpressions;

namespace ConMedRfid.Core.Gs1;

public static class Gs1Parser
{
    private const char GroupSeparator = (char)29;
    private static readonly Regex NormalizePattern = new(@"[\r\n\t]", RegexOptions.Compiled);
    private static readonly Regex HumanReadableAiPattern = new(@"\((\d{2,3})\)", RegexOptions.Compiled);
    private static readonly Regex ScannerAiEqualsPattern = new(@"\)(\d{2,3})=", RegexOptions.Compiled);
    private static readonly Regex LeadingAiEqualsPattern = new(@"^(\d{2,3})=", RegexOptions.Compiled);

    public static FirstScanParseResult ParseFirstScanBarcode(string firstBarcodeRaw)
    {
        var firstScan = ParseGs1Barcode(firstBarcodeRaw);

        if (string.IsNullOrEmpty(firstScan.Fields.Ai01))
        {
            throw new InvalidOperationException("La primera lectura no contiene GTIN en AI 01");
        }

        return new FirstScanParseResult(
            firstScan.NormalizedRaw,
            firstScan.Fields,
            firstScan.Fields.Ai01);
    }

    public static DoubleScanParseResult ParseDoubleScanReading(
        DoubleScanValidationConfig partConfig,
        string firstBarcodeRaw,
        string secondBarcodeRaw)
    {
        var resolvedFirstScan = ParseFirstScanBarcode(firstBarcodeRaw);
        var secondScan = ParseGs1Barcode(
            secondBarcodeRaw,
            new ParseGs1BarcodeOptions(partConfig.ExpectedLotLength));

        if (!string.Equals(resolvedFirstScan.Gtin, partConfig.ExpectedGtin, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "La primera lectura no coincide con el GTIN esperado para el numero de parte");
        }

        if (string.IsNullOrEmpty(secondScan.Fields.Ai11))
        {
            throw new InvalidOperationException("La segunda lectura no contiene fecha de manufactura en AI 11");
        }

        if (string.IsNullOrEmpty(secondScan.Fields.Ai10))
        {
            throw new InvalidOperationException("La segunda lectura no contiene lote en AI 10");
        }

        var lot = secondScan.Fields.Ai10;

        if (lot.Length != partConfig.ExpectedLotLength)
        {
            throw new InvalidOperationException(
                $"El lote obtenido no cumple la longitud esperada de {partConfig.ExpectedLotLength} caracteres");
        }

        return new DoubleScanParseResult(
            resolvedFirstScan.FirstBarcodeRaw,
            secondScan.NormalizedRaw,
            resolvedFirstScan.FirstScanFields,
            secondScan.Fields,
            resolvedFirstScan.Gtin,
            lot,
            secondScan.Fields.Ai11,
            [
                "first_scan_ai01_gtin",
                "second_scan_ai11_manufacture_date",
                "second_scan_ai10_lot",
            ]);
    }

    public static DoubleScanVerificationParseResult ParseDoubleScanVerificationReading(
        string firstBarcodeRaw,
        string secondBarcodeRaw)
    {
        var resolvedFirstScan = ParseFirstScanBarcode(firstBarcodeRaw);
        var secondScan = ParseGs1Barcode(secondBarcodeRaw);

        if (string.IsNullOrEmpty(secondScan.Fields.Ai11))
        {
            throw new InvalidOperationException("La segunda lectura no contiene fecha de manufactura en AI 11");
        }

        if (string.IsNullOrEmpty(secondScan.Fields.Ai10))
        {
            throw new InvalidOperationException("La segunda lectura no contiene lote en AI 10");
        }

        return new DoubleScanVerificationParseResult(
            resolvedFirstScan.FirstBarcodeRaw,
            secondScan.NormalizedRaw,
            resolvedFirstScan.FirstScanFields,
            secondScan.Fields,
            resolvedFirstScan.Gtin,
            secondScan.Fields.Ai10,
            secondScan.Fields.Ai11,
            [
                "first_scan_ai01_gtin",
                "second_scan_ai11_manufacture_date",
                "second_scan_ai10_lot",
            ]);
    }

    public static SingleScanParseResult ParseSingleScanReading(
        string rawScan,
        SingleScanValidationConfig? validationConfig = null)
    {
        validationConfig ??= new SingleScanValidationConfig();

        var scan = ParseGs1Barcode(
            rawScan,
            validationConfig.ExpectedLotLength is int lotLength
                ? new ParseGs1BarcodeOptions(lotLength)
                : null);

        if (string.IsNullOrEmpty(scan.Fields.Ai01))
        {
            throw new InvalidOperationException("La lectura single scan no contiene GTIN en AI 01");
        }

        if (string.IsNullOrEmpty(scan.Fields.Ai11))
        {
            throw new InvalidOperationException("La lectura single scan no contiene fecha de manufactura en AI 11");
        }

        if (string.IsNullOrEmpty(scan.Fields.Ai10))
        {
            throw new InvalidOperationException("La lectura single scan no contiene lote en AI 10");
        }

        if (!string.IsNullOrEmpty(validationConfig.ExpectedGtin)
            && !string.Equals(scan.Fields.Ai01, validationConfig.ExpectedGtin, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "La lectura single scan no coincide con el GTIN esperado para el numero de parte");
        }

        if (validationConfig.ExpectedLotLength is int expectedLotLength
            && scan.Fields.Ai10.Length != expectedLotLength)
        {
            throw new InvalidOperationException(
                $"El lote obtenido no cumple la longitud esperada de {expectedLotLength} caracteres");
        }

        return new SingleScanParseResult(
            scan.NormalizedRaw,
            scan.Fields,
            scan.Fields.Ai01,
            scan.Fields.Ai10,
            scan.Fields.Ai11,
            [
                "single_scan_ai01_gtin",
                "single_scan_ai11_manufacture_date",
                "single_scan_ai10_lot",
            ]);
    }

    private sealed record ParseGs1BarcodeOptions(int? ExpectedLotLength = null);

    private static ParsedGs1Barcode ParseGs1Barcode(string raw, ParseGs1BarcodeOptions? options = null)
    {
        options ??= new ParseGs1BarcodeOptions();
        var normalizedRaw = NormalizeScanValue(raw);
        var fields = new Gs1Fields();
        var cursor = 0;

        while (cursor < normalizedRaw.Length)
        {
            if (normalizedRaw[cursor] == GroupSeparator)
            {
                cursor += 1;
                continue;
            }

            if (TrySkipIgnorableGs1Element(normalizedRaw, cursor, out var skippedCursor))
            {
                cursor = skippedCursor;
                continue;
            }

            var ai = normalizedRaw.Substring(cursor, Math.Min(2, normalizedRaw.Length - cursor));

            if (ai == "01")
            {
                if (cursor + 16 > normalizedRaw.Length)
                {
                    throw new InvalidOperationException("El codigo GS1 no contiene un GTIN valido en AI 01");
                }

                var value = normalizedRaw.Substring(cursor + 2, 14);

                if (value.Length != 14)
                {
                    throw new InvalidOperationException("El codigo GS1 no contiene un GTIN valido en AI 01");
                }

                fields = fields with { Ai01 = value };
                cursor += 16;
                continue;
            }

            if (ai == "11")
            {
                if (cursor + 8 > normalizedRaw.Length)
                {
                    throw new InvalidOperationException("El codigo GS1 no contiene una fecha valida en AI 11");
                }

                var value = normalizedRaw.Substring(cursor + 2, 6);

                if (value.Length != 6)
                {
                    throw new InvalidOperationException("El codigo GS1 no contiene una fecha valida en AI 11");
                }

                fields = fields with { Ai11 = value };
                cursor += 8;
                continue;
            }

            if (ai == "10")
            {
                var lotStart = cursor + 2;
                var resolvedLot = ResolveVariableLengthField(normalizedRaw, lotStart, options);
                var value = resolvedLot.Value;

                if (string.IsNullOrEmpty(value))
                {
                    throw new InvalidOperationException("El codigo GS1 no contiene un lote valido en AI 10");
                }

                fields = fields with { Ai10 = value };
                cursor = resolvedLot.NextCursor;

                if (options.ExpectedLotLength is int)
                {
                    break;
                }

                continue;
            }

            cursor = normalizedRaw.Length;
        }

        return new ParsedGs1Barcode(raw, normalizedRaw, fields);
    }

    private static (string Value, int NextCursor) ResolveVariableLengthField(
        string normalizedRaw,
        int valueStart,
        ParseGs1BarcodeOptions options)
    {
        var separatorIndex = normalizedRaw.IndexOf(GroupSeparator, valueStart);

        if (separatorIndex != -1)
        {
            return (normalizedRaw[valueStart..separatorIndex], separatorIndex + 1);
        }

        if (options.ExpectedLotLength is int expectedLotLength)
        {
            var lotEnd = valueStart + expectedLotLength;
            var value = normalizedRaw.Substring(
                valueStart,
                Math.Min(expectedLotLength, normalizedRaw.Length - valueStart));

            return (value, lotEnd);
        }

        var remainder = normalizedRaw[valueStart..];
        var lot = TrimTrailingIgnorableSuffix(remainder);

        return (lot, valueStart + lot.Length);
    }

    private static bool TrySkipIgnorableGs1Element(string normalizedRaw, int cursor, out int nextCursor)
    {
        nextCursor = cursor;

        if (cursor >= normalizedRaw.Length)
        {
            return false;
        }

        if (cursor + 3 <= normalizedRaw.Length)
        {
            var ai3 = normalizedRaw.Substring(cursor, 3);

            if (ai3 is "240" or "241" or "242" or "243" or "244")
            {
                nextCursor = SkipVariableLengthValue(normalizedRaw, cursor + 3);
                return true;
            }
        }

        if (cursor + 2 <= normalizedRaw.Length
            && normalizedRaw.Substring(cursor, 2) == "20"
            && cursor + 4 <= normalizedRaw.Length)
        {
            nextCursor = cursor + 4;
            return true;
        }

        return false;
    }

    private static int SkipVariableLengthValue(string normalizedRaw, int valueStart)
    {
        var separatorIndex = normalizedRaw.IndexOf(GroupSeparator, valueStart);

        return separatorIndex == -1 ? normalizedRaw.Length : separatorIndex + 1;
    }

    private static string TrimTrailingIgnorableSuffix(string value)
    {
        var trimmed = value;

        while (trimmed.Length >= 4
            && trimmed[^4..^2] == "20"
            && char.IsDigit(trimmed[^2])
            && char.IsDigit(trimmed[^1]))
        {
            trimmed = trimmed[..^4];
        }

        return trimmed;
    }

    private static string NormalizeScanValue(string raw)
    {
        var normalized = NormalizePattern.Replace(raw, string.Empty).Trim();

        if (normalized.Contains('('))
        {
            normalized = HumanReadableAiPattern.Replace(normalized, "$1");
        }

        if (normalized.Contains('=')
            && (normalized.StartsWith(')') || ScannerAiEqualsPattern.IsMatch(normalized)))
        {
            if (normalized.StartsWith(')'))
            {
                normalized = normalized[1..];
            }

            normalized = ScannerAiEqualsPattern.Replace(normalized, "$1");
            normalized = LeadingAiEqualsPattern.Replace(normalized, "$1");
        }

        return normalized;
    }
}
