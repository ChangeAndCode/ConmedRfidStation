using ConMedRfid.Core.Gs1;
using ConMedRfid.Infrastructure.Documents;

namespace ConMedRfid.Infrastructure.Services;

public sealed record Gs1OrderCatalogResolution(
    string ReadingMode,
    string PartNumber,
    string? Gtin,
    string? RfidProgram,
    string? PartConfigId = null,
    string? ExpectedLot = null,
    string? ExpectedManufactureDate = null);

public sealed class ServiceOrderGs1CatalogService
{
    private readonly PartConfigRepository _partConfigs;

    public ServiceOrderGs1CatalogService(PartConfigRepository partConfigs)
    {
        _partConfigs = partConfigs;
    }

    public async Task<Gs1OrderCatalogResolution> ResolveSingleScanAsync(
        string rawScan,
        CancellationToken cancellationToken = default)
    {
        var parsed = Gs1Parser.ParseSingleScanReading(rawScan.Trim());
        var configs = await _partConfigs.ListActiveSingleScanByExpectedGtinAsync(
            parsed.Gtin,
            cancellationToken);

        if (configs.Count == 0)
        {
            throw new InvalidOperationException(
                "No hay un numero de parte single scan activo para el GTIN escaneado");
        }

        if (configs.Count > 1)
        {
            throw new InvalidOperationException(
                "Hay mas de un numero de parte single scan para el GTIN escaneado; revisa el catalogo");
        }

        var config = configs[0];
        return new Gs1OrderCatalogResolution(
            ServiceOrderReadingModes.SingleScan,
            config.PartNumber,
            parsed.Gtin,
            config.RfidProgram,
            ExpectedLot: parsed.Lot,
            ExpectedManufactureDate: parsed.ManufactureDate);
    }

    public async Task<Gs1OrderCatalogResolution> ResolveDoubleScanAsync(
        string firstBarcodeRaw,
        string secondBarcodeRaw,
        CancellationToken cancellationToken = default)
    {
        var firstScan = Gs1Parser.ParseFirstScanBarcode(firstBarcodeRaw.Trim());
        var configs = await _partConfigs.ListActiveDoubleScanByGtinAsync(firstScan.Gtin, cancellationToken);

        if (configs.Count == 0)
        {
            throw new InvalidOperationException(
                "No hay un numero de parte de doble lectura activo para el GTIN escaneado");
        }

        if (configs.Count > 1)
        {
            throw new InvalidOperationException(
                "Hay mas de un numero de parte de doble lectura para el GTIN; selecciona manualmente en catalogo");
        }

        var config = configs[0];
        var resolved = PartConfigRepository.ResolveDoubleScanConfig(config);
        var parsedDouble = Gs1Parser.ParseDoubleScanReading(
            new DoubleScanValidationConfig(resolved.ExpectedGtin, resolved.ExpectedLotLength),
            firstScan.FirstBarcodeRaw,
            secondBarcodeRaw.Trim());

        return new Gs1OrderCatalogResolution(
            ServiceOrderReadingModes.DoubleScan,
            resolved.PartNumber,
            resolved.ExpectedGtin,
            resolved.RfidProgram,
            resolved.PartConfigId,
            ExpectedLot: parsedDouble.Lot,
            ExpectedManufactureDate: parsedDouble.ManufactureDate);
    }

    public async Task<Gs1OrderCatalogResolution> ResolveManualAsync(
        string rawScan,
        CancellationToken cancellationToken = default)
    {
        var firstScan = Gs1Parser.ParseFirstScanBarcode(rawScan.Trim());
        var configs = await _partConfigs.ListActiveManualByExpectedGtinAsync(
            firstScan.Gtin,
            cancellationToken);

        if (configs.Count == 0)
        {
            throw new InvalidOperationException(
                "No hay un numero de parte manual activo para el GTIN escaneado");
        }

        if (configs.Count > 1)
        {
            throw new InvalidOperationException(
                "Hay mas de un numero de parte manual para el GTIN escaneado; selecciona manualmente en catalogo");
        }

        var config = configs[0];
        return new Gs1OrderCatalogResolution(
            ServiceOrderReadingModes.Manual,
            config.PartNumber,
            firstScan.Gtin,
            config.RfidProgram);
    }
}
