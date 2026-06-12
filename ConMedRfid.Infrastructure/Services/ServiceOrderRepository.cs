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
            .Find(order => order.Status == "open")
            .SortByDescending(order => order.CreatedAt)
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
}
