using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using ConMedRfid.Infrastructure.Services;
using MongoDB.Bson;
using MongoDB.Driver;

var seeds = new[]
{
    new SeedUser("test@conmed.com", "test", "test", UserRoles.Admin),
    new SeedUser("supervisor@conmed.com", "supervisor", "test", UserRoles.Supervisor),
};

var context = new MongoDbContext(new MongoDbSettings());

foreach (var seed in seeds)
{
    await UpsertUserAsync(context, seed);
}

static async Task UpsertUserAsync(MongoDbContext context, SeedUser seed)
{
    var existing = await context.Users
        .Find(user => user.Email == seed.Email)
        .FirstOrDefaultAsync();

    if (existing is not null)
    {
        existing.Username = seed.Username;
        existing.PasswordHash = PasswordHasher.CreateHash(seed.Password);
        existing.IsActive = true;
        existing.Role = seed.Role;
        existing.UpdatedAt = DateTime.UtcNow;
        await context.Users.ReplaceOneAsync(user => user.Id == existing.Id, existing);
        Console.WriteLine($"Usuario actualizado ({seed.Role}): {seed.Email} / {seed.Password}");
        return;
    }

    var now = DateTime.UtcNow;
    await context.Users.InsertOneAsync(new UserDocument
    {
        Id = ObjectId.GenerateNewId().ToString(),
        Username = seed.Username,
        Email = seed.Email,
        PasswordHash = PasswordHasher.CreateHash(seed.Password),
        Role = seed.Role,
        IsActive = true,
        CreatedAt = now,
        UpdatedAt = now,
    });

    Console.WriteLine($"Usuario creado ({seed.Role}): {seed.Email} / {seed.Password}");
}

internal sealed record SeedUser(string Email, string Username, string Password, string Role);
