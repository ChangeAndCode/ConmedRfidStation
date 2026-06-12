using ConMedRfid.Core.Legacy;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class PartConfigRepository
{
    private readonly MongoDbContext _context;

    public PartConfigRepository(MongoDbContext context)
    {
        _context = context;
    }

    public async Task<List<PartConfigDocument>> ListActiveLegacyAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.PartConfigs
            .Find(config =>
                config.IsActive &&
                config.UsesLegacyRfidPayload &&
                config.LegacyRfidPartNumber != null)
            .SortBy(config => config.PartNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<PartConfigDocument>> ListActiveByReadingModeAsync(
        string readingMode,
        CancellationToken cancellationToken = default) =>
        await _context.PartConfigs
            .Find(config => config.IsActive && config.ReadingMode == readingMode)
            .SortBy(config => config.PartNumber)
            .ToListAsync(cancellationToken);

    public async Task<PartConfigDocument?> FindActiveByPartNumberAsync(
        string partNumber,
        CancellationToken cancellationToken = default)
    {
        var normalizedPartNumber = partNumber.Trim().ToUpperInvariant();

        return await _context.PartConfigs
            .Find(config => config.IsActive && config.PartNumber == normalizedPartNumber)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<PartConfigDocument?> FindActiveByPartNumberAndModeAsync(
        string partNumber,
        string readingMode,
        CancellationToken cancellationToken = default)
    {
        var normalizedPartNumber = partNumber.Trim().ToUpperInvariant();

        return await _context.PartConfigs
            .Find(config =>
                config.IsActive &&
                config.PartNumber == normalizedPartNumber &&
                config.ReadingMode == readingMode)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<PartConfigDocument?> FindActiveDoubleScanByIdAsync(
        string partConfigId,
        CancellationToken cancellationToken = default)
    {
        if (!MongoDB.Bson.ObjectId.TryParse(partConfigId, out _))
        {
            return null;
        }

        return await _context.PartConfigs
            .Find(config =>
                config.Id == partConfigId &&
                config.IsActive &&
                config.ReadingMode == ServiceOrderReadingModes.DoubleScan)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<PartConfigDocument>> ListActiveDoubleScanByGtinAsync(
        string expectedGtin,
        CancellationToken cancellationToken = default) =>
        await _context.PartConfigs
            .Find(config =>
                config.IsActive &&
                config.ReadingMode == ServiceOrderReadingModes.DoubleScan &&
                config.ExpectedGtin == expectedGtin)
            .SortBy(config => config.PartNumber)
            .ToListAsync(cancellationToken);

    public async Task<List<PartConfigDocument>> ListActiveSingleScanByExpectedGtinAsync(
        string expectedGtin,
        CancellationToken cancellationToken = default) =>
        await _context.PartConfigs
            .Find(config =>
                config.IsActive &&
                config.ReadingMode == ServiceOrderReadingModes.SingleScan &&
                config.ExpectedGtin == expectedGtin)
            .SortBy(config => config.PartNumber)
            .ToListAsync(cancellationToken);

    public async Task<List<PartConfigDocument>> ListActiveManualByExpectedGtinAsync(
        string expectedGtin,
        CancellationToken cancellationToken = default) =>
        await _context.PartConfigs
            .Find(config =>
                config.IsActive &&
                config.ReadingMode == ServiceOrderReadingModes.Manual &&
                config.ExpectedGtin == expectedGtin)
            .SortBy(config => config.PartNumber)
            .ToListAsync(cancellationToken);

    public static ResolvedDoubleScanPartConfig ResolveDoubleScanConfig(PartConfigDocument partConfig)
    {
        if (string.IsNullOrWhiteSpace(partConfig.RfidProgram))
        {
            throw new InvalidOperationException("La configuracion del numero de parte no tiene RFID program");
        }

        if (string.IsNullOrWhiteSpace(partConfig.ExpectedGtin))
        {
            throw new InvalidOperationException("La configuracion del numero de parte no tiene GTIN esperado");
        }

        if (partConfig.ExpectedLotLength is not int expectedLotLength)
        {
            throw new InvalidOperationException(
                "La configuracion del numero de parte no tiene longitud de lote esperada");
        }

        return new ResolvedDoubleScanPartConfig(
            partConfig.Id,
            partConfig.PartNumber,
            partConfig.RfidProgram,
            partConfig.ExpectedGtin,
            expectedLotLength);
    }

    public async Task<ResolvedLegacyPartMapping> ResolveLegacyMappingAsync(
        string backendPartNumber,
        CancellationToken cancellationToken = default)
    {
        var partConfig = await FindActiveByPartNumberAsync(backendPartNumber, cancellationToken);

        if (partConfig is null)
        {
            throw new InvalidOperationException(
                $"No existe una configuracion activa para el numero de parte {backendPartNumber}.");
        }

        return LegacyPartMapping.Resolve(new LegacyPartMappingInput(
            partConfig.PartNumber,
            partConfig.UsesLegacyRfidPayload,
            partConfig.LegacyRfidPartNumber,
            partConfig.Id,
            partConfig.ReadingMode));
    }
}
