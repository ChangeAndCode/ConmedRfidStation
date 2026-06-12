using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class UserRepository
{
    private readonly MongoDbContext _context;

    public UserRepository(MongoDbContext context)
    {
        _context = context;
    }

    public Task<long> CountAsync(CancellationToken cancellationToken = default) =>
        _context.Users.CountDocumentsAsync(FilterDefinition<UserDocument>.Empty, cancellationToken: cancellationToken);

    public Task<List<UserDocument>> ListAsync(CancellationToken cancellationToken = default) =>
        _context.Users
            .Find(FilterDefinition<UserDocument>.Empty)
            .SortByDescending(user => user.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<UserDocument?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        _context.Users.Find(user => user.Id == id).FirstOrDefaultAsync(cancellationToken)!;

    public Task<UserDocument?> FindActiveByEmailAsync(
        string email,
        CancellationToken cancellationToken = default) =>
        _context.Users
            .Find(user => user.Email == email && user.IsActive)
            .FirstOrDefaultAsync(cancellationToken)!;

    public async Task InsertAsync(UserDocument user, CancellationToken cancellationToken = default)
    {
        await _context.Users.InsertOneAsync(user, cancellationToken: cancellationToken);
    }

    public async Task ReplaceAsync(UserDocument user, CancellationToken cancellationToken = default)
    {
        user.UpdatedAt = DateTime.UtcNow;
        await _context.Users.ReplaceOneAsync(
            existing => existing.Id == user.Id,
            user,
            cancellationToken: cancellationToken);
    }

    public Task<DeleteResult> DeleteByIdAsync(string id, CancellationToken cancellationToken = default) =>
        _context.Users.DeleteOneAsync(user => user.Id == id, cancellationToken);
}
