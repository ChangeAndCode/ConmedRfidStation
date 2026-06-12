using ConMedRfid.Core.Catalog;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class PrintInterruptionCatalogService
{
    private readonly MongoDbContext _context;

    public PrintInterruptionCatalogService(MongoDbContext context)
    {
        _context = context;
    }

    public Task<List<PrintInterruptionDocument>> ListAsync(CancellationToken cancellationToken = default) =>
        _context.PrintInterruptions
            .Find(FilterDefinition<PrintInterruptionDocument>.Empty)
            .SortBy(interruption => interruption.Title)
            .ToListAsync(cancellationToken);

    public async Task<PrintInterruptionDocument> CreateAsync(
        string title,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var document = new PrintInterruptionDocument
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Title = CatalogValidation.NormalizePrintInterruptionTitle(title),
            CreatedAt = now,
            UpdatedAt = now,
        };

        try
        {
            await _context.PrintInterruptions.InsertOneAsync(document, cancellationToken: cancellationToken);
            return document;
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new InvalidOperationException("Ya existe una interrupcion de impresion con ese titulo");
        }
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var result = await _context.PrintInterruptions.DeleteOneAsync(
            interruption => interruption.Id == id,
            cancellationToken);

        if (result.DeletedCount == 0)
        {
            throw new InvalidOperationException("Interrupcion de impresion no encontrada");
        }
    }
}
