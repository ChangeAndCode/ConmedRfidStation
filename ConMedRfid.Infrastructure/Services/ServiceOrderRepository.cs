using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class ServiceOrderRepository
{
    private readonly MongoDbContext _context;

    public ServiceOrderRepository(MongoDbContext context)
    {
        _context = context;
    }

    public async Task<List<ServiceOrderDocument>> ListOpenAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.ServiceOrders
            .Find(order => order.Status == ServiceOrderStatuses.Open)
            .SortByDescending(order => order.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ServiceOrderDocument>> ListAsync(
        ServiceOrderListFilters filters,
        CancellationToken cancellationToken = default)
    {
        var filterBuilder = Builders<ServiceOrderDocument>.Filter;
        var clauses = new List<FilterDefinition<ServiceOrderDocument>>();

        if (!string.IsNullOrWhiteSpace(filters.Folio))
        {
            clauses.Add(filterBuilder.Eq(order => order.Folio, filters.Folio.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(filters.Status))
        {
            clauses.Add(filterBuilder.Eq(order => order.Status, filters.Status.Trim().ToLowerInvariant()));
        }

        if (!string.IsNullOrWhiteSpace(filters.ReadingMode))
        {
            clauses.Add(filterBuilder.Eq(order => order.ReadingMode, filters.ReadingMode.Trim().ToLowerInvariant()));
        }

        if (!string.IsNullOrWhiteSpace(filters.PartNumber))
        {
            clauses.Add(filterBuilder.Eq(
                order => order.PartNumber,
                filters.PartNumber.Trim().ToUpperInvariant()));
        }

        if (!string.IsNullOrWhiteSpace(filters.Gtin))
        {
            clauses.Add(filterBuilder.Eq(order => order.Gtin, filters.Gtin.Trim()));
        }

        var filter = clauses.Count > 0
            ? filterBuilder.And(clauses)
            : filterBuilder.Empty;

        return await _context.ServiceOrders
            .Find(filter)
            .SortByDescending(order => order.CreatedAt)
            .ThenBy(order => order.Folio)
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceOrderDocument?> FindByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        return await _context.ServiceOrders
            .Find(order => order.Id == id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task InsertAsync(
        ServiceOrderDocument order,
        CancellationToken cancellationToken = default)
    {
        await _context.ServiceOrders.InsertOneAsync(order, cancellationToken: cancellationToken);
    }

    public async Task ReplaceAsync(
        ServiceOrderDocument order,
        CancellationToken cancellationToken = default)
    {
        order.UpdatedAt = DateTime.UtcNow;
        await _context.ServiceOrders.ReplaceOneAsync(
            existing => existing.Id == order.Id,
            order,
            cancellationToken: cancellationToken);
    }
}
