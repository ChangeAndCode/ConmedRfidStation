using ConMedRfid.Core.Catalog;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class RfidProgramCatalogService
{
    private readonly MongoDbContext _context;

    public RfidProgramCatalogService(MongoDbContext context)
    {
        _context = context;
    }

    public Task<List<RfidProgramDocument>> ListAsync(
        bool? isActive = null,
        CancellationToken cancellationToken = default)
    {
        var filter = isActive is bool active
            ? Builders<RfidProgramDocument>.Filter.Eq(program => program.IsActive, active)
            : Builders<RfidProgramDocument>.Filter.Empty;

        return _context.RfidPrograms.Find(filter).SortBy(program => program.Value).ToListAsync(cancellationToken);
    }

    public async Task<RfidProgramDocument> CreateAsync(
        RfidProgramMutationInput input,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var document = new RfidProgramDocument
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Value = CatalogValidation.NormalizeRfidProgram(input.Value),
            IsActive = input.IsActive,
            CreatedAt = now,
            UpdatedAt = now,
        };

        try
        {
            await _context.RfidPrograms.InsertOneAsync(document, cancellationToken: cancellationToken);
            return document;
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new InvalidOperationException("El RFID program ya existe");
        }
    }

    public async Task<RfidProgramDocument> UpdateAsync(
        string id,
        RfidProgramMutationInput input,
        CancellationToken cancellationToken = default)
    {
        var program = await FindByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("RFID program no encontrado");

        var nextValue = CatalogValidation.NormalizeRfidProgram(input.Value);
        if (!input.IsActive)
        {
            await EnsureNotInUseAsync(program.Value, cancellationToken);
        }

        var previousValue = program.Value;
        program.Value = nextValue;
        program.IsActive = input.IsActive;
        program.UpdatedAt = DateTime.UtcNow;
        await ReplaceAsync(program, cancellationToken);

        if (!string.Equals(previousValue, nextValue, StringComparison.Ordinal))
        {
            await _context.PartConfigs.UpdateManyAsync(
                Builders<PartConfigDocument>.Filter.Eq(config => config.RfidProgram, previousValue),
                Builders<PartConfigDocument>.Update.Set(config => config.RfidProgram, nextValue),
                cancellationToken: cancellationToken);
        }

        return program;
    }

    public async Task<RfidProgramDocument> DeactivateAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var program = await FindByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("RFID program no encontrado");

        await EnsureNotInUseAsync(program.Value, cancellationToken);
        program.IsActive = false;
        program.UpdatedAt = DateTime.UtcNow;
        await ReplaceAsync(program, cancellationToken);
        return program;
    }

    public Task<RfidProgramDocument?> FindActiveByValueAsync(
        string value,
        CancellationToken cancellationToken = default)
    {
        var normalized = value.Trim().ToUpperInvariant();
        return _context.RfidPrograms
            .Find(program => program.IsActive && program.Value == normalized)
            .FirstOrDefaultAsync(cancellationToken)!;
    }

    public async Task EnsureCatalogEntryAsync(string value, CancellationToken cancellationToken = default)
    {
        var normalized = CatalogValidation.NormalizeOptionalRfidProgram(value);
        if (normalized is null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        await _context.RfidPrograms.UpdateOneAsync(
            Builders<RfidProgramDocument>.Filter.Eq(program => program.Value, normalized),
            Builders<RfidProgramDocument>.Update
                .SetOnInsert(program => program.Value, normalized)
                .SetOnInsert(program => program.IsActive, true)
                .SetOnInsert(program => program.CreatedAt, now)
                .SetOnInsert(program => program.UpdatedAt, now),
            new UpdateOptions { IsUpsert = true },
            cancellationToken);
    }

    private async Task<RfidProgramDocument?> FindByIdAsync(string id, CancellationToken cancellationToken) =>
        await _context.RfidPrograms.Find(program => program.Id == id).FirstOrDefaultAsync(cancellationToken);

    private async Task ReplaceAsync(RfidProgramDocument program, CancellationToken cancellationToken) =>
        await _context.RfidPrograms.ReplaceOneAsync(
            existing => existing.Id == program.Id,
            program,
            cancellationToken: cancellationToken);

    private async Task EnsureNotInUseAsync(string value, CancellationToken cancellationToken)
    {
        var count = await _context.PartConfigs.CountDocumentsAsync(
            config => config.RfidProgram == value && config.IsActive,
            cancellationToken: cancellationToken);

        if (count > 0)
        {
            throw new InvalidOperationException("No se puede desactivar el RFID program porque esta en uso");
        }
    }
}
