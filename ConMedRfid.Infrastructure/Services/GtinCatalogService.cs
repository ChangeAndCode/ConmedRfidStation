using ConMedRfid.Core.Catalog;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class GtinCatalogService
{
    private readonly MongoDbContext _context;

    public GtinCatalogService(MongoDbContext context)
    {
        _context = context;
    }

    public Task<List<GtinDocument>> ListAsync(
        bool? isActive = null,
        CancellationToken cancellationToken = default)
    {
        var filter = isActive is bool active
            ? Builders<GtinDocument>.Filter.Eq(gtin => gtin.IsActive, active)
            : Builders<GtinDocument>.Filter.Empty;

        return _context.Gtins.Find(filter).SortBy(gtin => gtin.Value).ToListAsync(cancellationToken);
    }

    public async Task<GtinDocument> CreateAsync(
        GtinMutationInput input,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var document = new GtinDocument
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Value = CatalogValidation.NormalizeGtin(input.Value),
            IsActive = input.IsActive,
            CreatedAt = now,
            UpdatedAt = now,
        };

        try
        {
            await _context.Gtins.InsertOneAsync(document, cancellationToken: cancellationToken);
            return document;
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new InvalidOperationException("El GTIN ya existe");
        }
    }

    public async Task<GtinDocument> UpdateAsync(
        string id,
        GtinMutationInput input,
        CancellationToken cancellationToken = default)
    {
        var gtin = await FindByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("GTIN no encontrado");

        var nextValue = CatalogValidation.NormalizeGtin(input.Value);
        if (!input.IsActive)
        {
            await EnsureNotInUseAsync(gtin.Value, cancellationToken);
        }

        var previousValue = gtin.Value;
        gtin.Value = nextValue;
        gtin.IsActive = input.IsActive;
        gtin.UpdatedAt = DateTime.UtcNow;
        await ReplaceAsync(gtin, cancellationToken);

        if (!string.Equals(previousValue, nextValue, StringComparison.Ordinal))
        {
            await _context.PartConfigs.UpdateManyAsync(
                Builders<PartConfigDocument>.Filter.Eq(config => config.ExpectedGtin, previousValue),
                Builders<PartConfigDocument>.Update.Set(config => config.ExpectedGtin, nextValue),
                cancellationToken: cancellationToken);
        }

        return gtin;
    }

    public async Task<GtinDocument> DeactivateAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var gtin = await FindByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("GTIN no encontrado");

        await EnsureNotInUseAsync(gtin.Value, cancellationToken);
        gtin.IsActive = false;
        gtin.UpdatedAt = DateTime.UtcNow;
        await ReplaceAsync(gtin, cancellationToken);
        return gtin;
    }

    public Task<GtinDocument?> FindActiveByValueAsync(
        string value,
        CancellationToken cancellationToken = default) =>
        _context.Gtins
            .Find(gtin => gtin.IsActive && gtin.Value == value.Trim())
            .FirstOrDefaultAsync(cancellationToken)!;

    private async Task<GtinDocument?> FindByIdAsync(string id, CancellationToken cancellationToken) =>
        await _context.Gtins.Find(gtin => gtin.Id == id).FirstOrDefaultAsync(cancellationToken);

    private async Task ReplaceAsync(GtinDocument gtin, CancellationToken cancellationToken) =>
        await _context.Gtins.ReplaceOneAsync(
            existing => existing.Id == gtin.Id,
            gtin,
            cancellationToken: cancellationToken);

    private async Task EnsureNotInUseAsync(string value, CancellationToken cancellationToken)
    {
        var count = await _context.PartConfigs.CountDocumentsAsync(
            config => config.ExpectedGtin == value && config.IsActive,
            cancellationToken: cancellationToken);

        if (count > 0)
        {
            throw new InvalidOperationException("No se puede desactivar el GTIN porque esta en uso");
        }
    }
}
