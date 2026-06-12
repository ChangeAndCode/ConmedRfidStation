using ConMedRfid.Core.Catalog;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class ResponsibleCatalogService
{
    private readonly MongoDbContext _context;

    public ResponsibleCatalogService(MongoDbContext context)
    {
        _context = context;
    }

    public Task<List<ResponsibleDocument>> ListAsync(CancellationToken cancellationToken = default) =>
        _context.Responsibles
            .Find(FilterDefinition<ResponsibleDocument>.Empty)
            .SortByDescending(responsible => responsible.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<ResponsibleDocument> CreateAsync(
        ResponsibleMutationInput input,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var document = new ResponsibleDocument
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = CatalogValidation.NormalizeRepresentativeName(input.Name, "name"),
            Area = NormalizeArea(input.Area),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _context.Responsibles.InsertOneAsync(document, cancellationToken: cancellationToken);
        return document;
    }

    public async Task<ResponsibleDocument> UpdateAsync(
        string id,
        ResponsibleMutationInput input,
        CancellationToken cancellationToken = default)
    {
        var document = await FindByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("Responsable no encontrado");

        document.Name = CatalogValidation.NormalizeRepresentativeName(input.Name, "name");
        document.Area = NormalizeArea(input.Area);
        document.UpdatedAt = DateTime.UtcNow;
        await ReplaceAsync(document, cancellationToken);
        return document;
    }

    public async Task<ResponsibleDocument> ToggleStatusAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var document = await FindByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("Responsable no encontrado");

        document.IsActive = !document.IsActive;
        document.UpdatedAt = DateTime.UtcNow;
        await ReplaceAsync(document, cancellationToken);
        return document;
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var result = await _context.Responsibles.DeleteOneAsync(
            responsible => responsible.Id == id,
            cancellationToken);

        if (result.DeletedCount == 0)
        {
            throw new InvalidOperationException("Responsable no encontrado");
        }
    }

    private static string NormalizeArea(string area)
    {
        var normalized = area.Trim().ToLowerInvariant();
        if (normalized is not (ResponsibleAreas.Manufactura or ResponsibleAreas.Calidad))
        {
            throw new InvalidOperationException("El area del responsable no es valida");
        }

        return normalized;
    }

    private async Task<ResponsibleDocument?> FindByIdAsync(string id, CancellationToken cancellationToken) =>
        await _context.Responsibles.Find(responsible => responsible.Id == id).FirstOrDefaultAsync(cancellationToken);

    private async Task ReplaceAsync(ResponsibleDocument document, CancellationToken cancellationToken) =>
        await _context.Responsibles.ReplaceOneAsync(
            responsible => responsible.Id == document.Id,
            document,
            cancellationToken: cancellationToken);
}
