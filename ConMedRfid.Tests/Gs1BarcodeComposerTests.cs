using ConMedRfid.Core.Gs1;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class Gs1BarcodeComposerTests
{
    [Fact]
    public void BuildSingleScanBarcode_RoundTripsWithParser()
    {
        const string raw = "0120845854081720112209011020220";
        var parsed = Gs1Parser.ParseSingleScanReading(raw);
        var composed = Gs1BarcodeComposer.BuildSingleScanBarcode(
            parsed.Gtin,
            parsed.ManufactureDate,
            parsed.Lot);

        var roundTrip = Gs1Parser.ParseSingleScanReading(composed);
        Assert.Equal(parsed.Gtin, roundTrip.Gtin);
        Assert.Equal(parsed.ManufactureDate, roundTrip.ManufactureDate);
        Assert.Equal(parsed.Lot, roundTrip.Lot);
    }

    [Fact]
    public void BuildDoubleScanBarcodes_RoundTripsWithParser()
    {
        const string first = "0100851136001566";
        const string second = "1124010110LOT123456";
        var parsed = Gs1Parser.ParseDoubleScanReading(
            new DoubleScanValidationConfig("00851136001566", 9),
            first,
            second);

        var composedFirst = Gs1BarcodeComposer.BuildDoubleScanFirstBarcode(parsed.Gtin);
        var composedSecond = Gs1BarcodeComposer.BuildDoubleScanSecondBarcode(
            parsed.ManufactureDate,
            parsed.Lot);

        var roundTrip = Gs1Parser.ParseDoubleScanReading(
            new DoubleScanValidationConfig("00851136001566", 9),
            composedFirst,
            composedSecond);

        Assert.Equal(parsed.Gtin, roundTrip.Gtin);
        Assert.Equal(parsed.ManufactureDate, roundTrip.ManufactureDate);
        Assert.Equal(parsed.Lot, roundTrip.Lot);
    }
}
