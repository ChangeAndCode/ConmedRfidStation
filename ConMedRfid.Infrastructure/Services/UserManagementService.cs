using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;

namespace ConMedRfid.Infrastructure.Services;

public sealed class UserManagementService
{
    private readonly UserRepository _users;

    public UserManagementService(MongoDbContext context)
    {
        _users = new UserRepository(context);
    }

    public async Task<List<PublicUser>> ListAsync(
        AuthUser actor,
        CancellationToken cancellationToken = default)
    {
        AuthService.EnsureAdmin(actor);
        var users = await _users.ListAsync(cancellationToken);
        return users.Select(AuthService.ToPublicUser).ToList();
    }

    public async Task<PublicUser> SetActiveAsync(
        AuthUser actor,
        string userId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        AuthService.EnsureAdmin(actor);

        if (!ObjectId.TryParse(userId, out _))
        {
            throw new InvalidOperationException("El id no es valido");
        }

        if (string.Equals(actor.Id, userId, StringComparison.Ordinal) && !isActive)
        {
            throw new InvalidOperationException("No puedes deshabilitar tu propio usuario");
        }

        var user = await _users.FindByIdAsync(userId, cancellationToken)
            ?? throw new InvalidOperationException("Usuario no encontrado");

        user.IsActive = isActive;
        await _users.ReplaceAsync(user, cancellationToken);
        return AuthService.ToPublicUser(user);
    }

    public async Task DeleteAsync(
        AuthUser actor,
        string userId,
        CancellationToken cancellationToken = default)
    {
        AuthService.EnsureAdmin(actor);

        if (!ObjectId.TryParse(userId, out _))
        {
            throw new InvalidOperationException("El id no es valido");
        }

        if (string.Equals(actor.Id, userId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("No puedes eliminar tu propio usuario");
        }

        var result = await _users.DeleteByIdAsync(userId, cancellationToken);
        if (result.DeletedCount == 0)
        {
            throw new InvalidOperationException("Usuario no encontrado");
        }
    }
}
