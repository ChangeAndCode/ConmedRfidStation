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

    public async Task<PartConfigDocument?> FindActiveByPartNumberAsync(
        string partNumber,
        CancellationToken cancellationToken = default)
    {
        var normalizedPartNumber = partNumber.Trim().ToUpperInvariant();

        return await _context.PartConfigs
            .Find(config => config.IsActive && config.PartNumber == normalizedPartNumber)
            .FirstOrDefaultAsync(cancellationToken);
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
