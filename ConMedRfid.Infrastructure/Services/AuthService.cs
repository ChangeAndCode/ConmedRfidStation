using ConMedRfid.Core.Auth;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class AuthService
{
    private readonly UserRepository _users;

    public AuthService(MongoDbContext context)
    {
        _users = new UserRepository(context);
    }

    public async Task<bool> HasUsersAsync(CancellationToken cancellationToken = default) =>
        await _users.CountAsync(cancellationToken) > 0;

    public async Task<AuthUser> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = AuthValidation.NormalizeEmail(email);
        AuthValidation.ValidateEmail(normalizedEmail);

        var user = await _users.FindActiveByEmailAsync(normalizedEmail, cancellationToken);
        if (user is null || !PasswordHasher.Verify(password, user.PasswordHash))
        {
            throw new InvalidOperationException("Correo o contraseña incorrectos");
        }

        user.LastLoginAt = DateTime.UtcNow;
        await _users.ReplaceAsync(user, cancellationToken);
        return ToAuthUser(user);
    }

    public async Task<PublicUser> RegisterFirstAdminAsync(
        RegisterUserInput input,
        CancellationToken cancellationToken = default)
    {
        if (await _users.CountAsync(cancellationToken) > 0)
        {
            throw new InvalidOperationException("Ya existen usuarios registrados");
        }

        return await CreateUserAsync(input with { Role = UserRoles.Admin }, cancellationToken);
    }

    public async Task<PublicUser> RegisterAsync(
        AuthUser actor,
        RegisterUserInput input,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin(actor);

        if (await _users.CountAsync(cancellationToken) == 0)
        {
            return await CreateUserAsync(input with { Role = UserRoles.Admin }, cancellationToken);
        }

        return await CreateUserAsync(input, cancellationToken);
    }

    private async Task<PublicUser> CreateUserAsync(
        RegisterUserInput input,
        CancellationToken cancellationToken)
    {
        var username = input.Username.Trim();
        var email = AuthValidation.NormalizeEmail(input.Email);
        var role = input.Role.Trim().ToLowerInvariant();

        AuthValidation.ValidateUsername(username);
        AuthValidation.ValidateEmail(email);
        AuthValidation.ValidatePassword(input.Password);

        if (role is not (UserRoles.Admin or UserRoles.Supervisor))
        {
            throw new InvalidOperationException("El rol no es valido");
        }

        var now = DateTime.UtcNow;
        var user = new UserDocument
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Username = username,
            Email = email,
            PasswordHash = PasswordHasher.CreateHash(input.Password),
            Role = role,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };

        try
        {
            await _users.InsertAsync(user, cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new InvalidOperationException(
                ex.Message.Contains("email", StringComparison.OrdinalIgnoreCase)
                    ? "El correo ya esta registrado"
                    : "El usuario ya esta registrado");
        }

        return ToPublicUser(user);
    }

    public static AuthUser ToAuthUser(UserDocument user) =>
        new(user.Id, user.Username, user.Email, user.Role);

    public static PublicUser ToPublicUser(UserDocument user) =>
        new(user.Id, user.Username, user.Email, user.Role, user.IsActive, user.CreatedAt, user.LastLoginAt);

    public static void EnsureAdmin(AuthUser actor)
    {
        if (!string.Equals(actor.Role, UserRoles.Admin, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("No tienes permisos para realizar esta accion");
        }
    }
}
