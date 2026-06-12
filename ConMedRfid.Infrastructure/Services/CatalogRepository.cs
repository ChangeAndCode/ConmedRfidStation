using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class CatalogRepository
{
    private readonly MongoDbContext _context;

    public CatalogRepository(MongoDbContext context)
    {
        _context = context;
    }

    public Task<GtinDocument?> FindActiveGtinAsync(
        string value,
        CancellationToken cancellationToken = default) =>
        _context.Gtins
            .Find(gtin => gtin.IsActive && gtin.Value == value.Trim())
            .FirstOrDefaultAsync(cancellationToken)!;

    public Task<RfidProgramDocument?> FindActiveRfidProgramAsync(
        string value,
        CancellationToken cancellationToken = default)
    {
        var normalized = value.Trim().ToUpperInvariant();
        return _context.RfidPrograms
            .Find(program => program.IsActive && program.Value == normalized)
            .FirstOrDefaultAsync(cancellationToken)!;
    }

    public Task<List<GtinDocument>> ListActiveGtinsAsync(
        CancellationToken cancellationToken = default) =>
        _context.Gtins
            .Find(gtin => gtin.IsActive)
            .SortBy(gtin => gtin.Value)
            .ToListAsync(cancellationToken);

    public Task<List<RfidProgramDocument>> ListActiveRfidProgramsAsync(
        CancellationToken cancellationToken = default) =>
        _context.RfidPrograms
            .Find(program => program.IsActive)
            .SortBy(program => program.Value)
            .ToListAsync(cancellationToken);
}
