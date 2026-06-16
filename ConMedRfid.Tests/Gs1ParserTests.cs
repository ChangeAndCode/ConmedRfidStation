using ConMedRfid.Core.Gs1;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class Gs1ParserTests
{
    [Fact]
    public void ParseSingleScanReading_ParsesGtinLotAndDate_FromBackendManualExample()
    {
        var result = Gs1Parser.ParseSingleScanReading("0120845854081720112209011020220");

        Assert.Equal("20845854081720", result.Gtin);
        Assert.Equal("220901", result.ManufactureDate);
        Assert.Equal("20220", result.Lot);
        Assert.Equal("0120845854081720112209011020220", result.RawScan);
    }

    [Fact]
    public void ParseSingleScanReading_WithValidation_AcceptsMatchingGtinAndLotLength()
    {
        const string rawScan = "01208458540817201125010110LOT123456";

        var result = Gs1Parser.ParseSingleScanReading(
            rawScan,
            new SingleScanValidationConfig("20845854081720", 9));

        Assert.Equal("20845854081720", result.Gtin);
        Assert.Equal("250101", result.ManufactureDate);
        Assert.Equal("LOT123456", result.Lot);
    }

    [Fact]
    public void ParseSingleScanReading_RejectsGtinMismatch()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Gs1Parser.ParseSingleScanReading(
                "0120845854081720112209011020220",
                new SingleScanValidationConfig("00000000000000", null)));
    }

    [Fact]
    public void ParseSingleScanReading_RejectsLotLengthMismatch()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Gs1Parser.ParseSingleScanReading(
                "0120845854081720112209011020220",
                new SingleScanValidationConfig(null, 9)));
    }

    [Fact]
    public void ParseFirstScanBarcode_ExtractsGtinOnly()
    {
        var result = Gs1Parser.ParseFirstScanBarcode("0100851136001566");

        Assert.Equal("00851136001566", result.Gtin);
        Assert.Equal("0100851136001566", result.FirstBarcodeRaw);
        Assert.Equal("00851136001566", result.FirstScanFields.Ai01);
    }

    [Fact]
    public void ParseDoubleScanReading_MatchesBackendManualExample()
    {
        var result = Gs1Parser.ParseDoubleScanReading(
            new DoubleScanValidationConfig("00851136001566", 9),
            "0100851136001566",
            "1124010110LOT123456");

        Assert.Equal("00851136001566", result.Gtin);
        Assert.Equal("LOT123456", result.Lot);
        Assert.Equal("240101", result.ManufactureDate);
        Assert.Equal("0100851136001566", result.FirstBarcodeRaw);
        Assert.Equal("1124010110LOT123456", result.SecondBarcodeRaw);
    }

    [Fact]
    public void ParseDoubleScanReading_RejectsInvalidLotLength()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Gs1Parser.ParseDoubleScanReading(
                new DoubleScanValidationConfig("00851136001566", 9),
                "0100851136001566",
                "1124010110BADLOT99"));
    }

    [Fact]
    public void ParseDoubleScanVerificationReading_ParsesWithoutGtinValidation()
    {
        var result = Gs1Parser.ParseDoubleScanVerificationReading(
            "0100851136001566",
            "1124010110LOT123456");

        Assert.Equal("00851136001566", result.Gtin);
        Assert.Equal("LOT123456", result.Lot);
        Assert.Equal("240101", result.ManufactureDate);
    }

    [Fact]
    public void ParseGs1Barcode_NormalizesWhitespaceAndGroupSeparators()
    {
        var raw = "01" + "20845854081720" + "\u001d" + "11" + "250101" + "\u001d" + "10" + "LOT123456";

        var result = Gs1Parser.ParseSingleScanReading(raw);

        Assert.Equal("20845854081720", result.Gtin);
        Assert.Equal("250101", result.ManufactureDate);
        Assert.Equal("LOT123456", result.Lot);
    }

    [Fact]
    public void ParseDoubleScanReading_IgnoresTrailingVariantAi20()
    {
        var result = Gs1Parser.ParseDoubleScanReading(
            new DoubleScanValidationConfig("10884524001425", 9),
            "0110884524001425",
            "11210524102021052442001");

        Assert.Equal("10884524001425", result.Gtin);
        Assert.Equal("202105244", result.Lot);
        Assert.Equal("210524", result.ManufactureDate);
    }

    [Fact]
    public void ParseDoubleScanReading_IgnoresTrailingAi241()
    {
        var result = Gs1Parser.ParseDoubleScanReading(
            new DoubleScanValidationConfig("00851136001566", 9),
            "0100851136001566",
            "1124010110LOT123456241CUSTOM");

        Assert.Equal("LOT123456", result.Lot);
        Assert.Equal("240101", result.ManufactureDate);
    }

    [Fact]
    public void ParseDoubleScanVerificationReading_IgnoresTrailingVariantAi20()
    {
        var result = Gs1Parser.ParseDoubleScanVerificationReading(
            "0110884524001425",
            "(11)210524(10)202105244(20)01");

        Assert.Equal("10884524001425", result.Gtin);
        Assert.Equal("202105244", result.Lot);
        Assert.Equal("210524", result.ManufactureDate);
    }

    [Fact]
    public void ParseSingleScanReading_RejectsUnsupportedAi()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Gs1Parser.ParseSingleScanReading("9920845854081720"));
    }
}
