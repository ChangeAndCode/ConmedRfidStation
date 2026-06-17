using System.Text;
using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using ConMedRfid.Infrastructure.Services;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using ProductionSeedTool;

if (args.Length == 0)
{
    PrintUsage();
    return 1;
}

var command = args[0].Trim().ToLowerInvariant();
return command switch
{
    "export" => await ExportAsync(args),
    "import" => await ImportAsync(args),
    "backup" => await BackupAsync(args),
    "restore" => await RestoreAsync(args),
    _ => PrintUsage(),
};

static int PrintUsage()
{
    Console.WriteLine("Uso:");
    Console.WriteLine("  ProductionSeedTool export <carpeta-salida>");
    Console.WriteLine("  ProductionSeedTool import [--seed-dir <carpeta>] [--force]");
    Console.WriteLine("  ProductionSeedTool backup <carpeta-salida>");
    Console.WriteLine("  ProductionSeedTool restore <carpeta-respaldo>");
    return 1;
}

static async Task<int> ExportAsync(string[] args)
{
    if (args.Length < 2)
    {
        Console.Error.WriteLine("Falta la carpeta de salida.");
        return 1;
    }

    var outputDir = Path.GetFullPath(args[1]);
    Directory.CreateDirectory(outputDir);

    var context = new MongoDbContext(new MongoDbSettings());
    foreach (var collectionName in ProductionSeedCatalog.CollectionNames)
    {
        var filter = BuildExportFilter(collectionName);
        var documents = await context.Database
            .GetCollection<BsonDocument>(collectionName)
            .Find(filter)
            .ToListAsync();

        var path = Path.Combine(outputDir, $"{collectionName}.json");
        await File.WriteAllTextAsync(path, SerializeDocuments(documents), Encoding.UTF8);
        Console.WriteLine($"Exportado {collectionName}: {documents.Count} documento(s)");
    }

  return 0;
}

static async Task<int> BackupAsync(string[] args)
{
    if (args.Length < 2)
    {
        Console.Error.WriteLine("Falta la carpeta de salida.");
        return 1;
    }

    var settings = new MongoDbSettings();
    try
    {
        await MongoDbConnectionProbe.EnsureAvailableAsync(
            settings.ConnectionString,
            settings.DatabaseName);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        return 1;
    }

    var outputDir = Path.GetFullPath(args[1]);
    Directory.CreateDirectory(outputDir);

    var context = new MongoDbContext(settings);
    var collectionNames = await context.Database.ListCollectionNames().ToListAsync();
    var manifest = new BsonDocument
    {
        { "databaseName", settings.DatabaseName },
        { "connectionString", settings.ConnectionString },
        { "createdAtUtc", DateTime.UtcNow },
        { "collections", new BsonArray(collectionNames) },
    };
    await File.WriteAllTextAsync(
        Path.Combine(outputDir, "_backup-manifest.json"),
        manifest.ToJson(),
        Encoding.UTF8);

    foreach (var collectionName in collectionNames.OrderBy(name => name, StringComparer.Ordinal))
    {
        var documents = await context.Database
            .GetCollection<BsonDocument>(collectionName)
            .Find(FilterDefinition<BsonDocument>.Empty)
            .ToListAsync();

        var path = Path.Combine(outputDir, $"{collectionName}.json");
        await File.WriteAllTextAsync(path, SerializeDocuments(documents), Encoding.UTF8);
        Console.WriteLine($"Respaldo {collectionName}: {documents.Count} documento(s)");
    }

    Console.WriteLine($"Respaldo completo en: {outputDir}");
    return 0;
}

static async Task<int> ImportAsync(string[] args)
{
    var seedDir = ResolveSeedDirectory(args);
    var force = args.Any(arg => arg.Equals("--force", StringComparison.OrdinalIgnoreCase));

    if (!Directory.Exists(seedDir))
    {
        Console.Error.WriteLine($"No existe la carpeta de seed: {seedDir}");
        return 1;
    }

    try
    {
        var settings = new MongoDbSettings();
        await MongoDbConnectionProbe.EnsureAvailableAsync(
            settings.ConnectionString,
            settings.DatabaseName);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        return 1;
    }

    var context = new MongoDbContext(new MongoDbSettings());
    var existingParts = await context.PartConfigs.CountDocumentsAsync(
        FilterDefinition<PartConfigDocument>.Empty);

    if (existingParts > 0 && !force)
    {
        Console.WriteLine("La base ya contiene catalogo. Seed omitido.");
        await EnsureDefaultUsersAsync(context);
        return 0;
    }

    var validationError = await ValidateProductionSeedAsync(seedDir);
    if (validationError is not null)
    {
        Console.Error.WriteLine(validationError);
        Console.Error.WriteLine("No se modifico la base de datos.");
        return 1;
    }

    foreach (var collectionName in ProductionSeedCatalog.CollectionNames)
    {
        var path = Path.Combine(seedDir, $"{collectionName}.json");
        var documents = DeserializeDocuments(await File.ReadAllTextAsync(path));
        if (documents.Count == 0)
        {
            Console.WriteLine($"Omitido {collectionName}: archivo vacio (coleccion no modificada).");
            continue;
        }

        var collection = context.Database.GetCollection<BsonDocument>(collectionName);
        await collection.DeleteManyAsync(FilterDefinition<BsonDocument>.Empty);
        await collection.InsertManyAsync(documents);
        Console.WriteLine($"Importado {collectionName}: {documents.Count} documento(s)");
    }

    await EnsureDefaultUsersAsync(context);
    Console.WriteLine("Seed de produccion completado.");
    return 0;
}

static async Task<int> RestoreAsync(string[] args)
{
    if (args.Length < 2)
    {
        Console.Error.WriteLine("Falta la carpeta de respaldo.");
        return 1;
    }

    var backupDir = Path.GetFullPath(args[1]);
    if (!Directory.Exists(backupDir))
    {
        Console.Error.WriteLine($"No existe la carpeta de respaldo: {backupDir}");
        return 1;
    }

    try
    {
        var settings = new MongoDbSettings();
        await MongoDbConnectionProbe.EnsureAvailableAsync(
            settings.ConnectionString,
            settings.DatabaseName);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        return 1;
    }

    var partConfigPath = Path.Combine(backupDir, $"{MongoCollectionNames.PartConfigs}.json");
    if (!File.Exists(partConfigPath))
    {
        Console.Error.WriteLine("El respaldo no contiene partconfigs.json.");
        return 1;
    }

    var partDocuments = DeserializeDocuments(await File.ReadAllTextAsync(partConfigPath));
    if (partDocuments.Count == 0)
    {
        Console.Error.WriteLine("El respaldo no contiene catalogo (partconfigs.json vacio).");
        return 1;
    }

    var context = new MongoDbContext(new MongoDbSettings());
    var collectionFiles = Directory
        .GetFiles(backupDir, "*.json")
        .Where(path => !string.Equals(
            Path.GetFileName(path),
            "_backup-manifest.json",
            StringComparison.OrdinalIgnoreCase))
        .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);

    foreach (var path in collectionFiles)
    {
        var collectionName = Path.GetFileNameWithoutExtension(path);
        var documents = DeserializeDocuments(await File.ReadAllTextAsync(path));
        if (documents.Count == 0)
        {
            Console.WriteLine($"Omitido {collectionName}: respaldo vacio.");
            continue;
        }

        var collection = context.Database.GetCollection<BsonDocument>(collectionName);
        await collection.DeleteManyAsync(FilterDefinition<BsonDocument>.Empty);
        await collection.InsertManyAsync(documents);
        Console.WriteLine($"Restaurado {collectionName}: {documents.Count} documento(s)");
    }

    await EnsureDefaultUsersAsync(context);
    Console.WriteLine($"Restauracion completada desde: {backupDir}");
    return 0;
}

static async Task<string?> ValidateProductionSeedAsync(string seedDir)
{
    var partConfigPath = Path.Combine(seedDir, $"{MongoCollectionNames.PartConfigs}.json");
    if (!File.Exists(partConfigPath))
    {
        return "Seed invalido: falta partconfigs.json.";
    }

    var partDocuments = DeserializeDocuments(await File.ReadAllTextAsync(partConfigPath));
    if (partDocuments.Count == 0)
    {
        return "Seed invalido: partconfigs.json esta vacio. No se puede borrar el catalogo existente.";
    }

    foreach (var collectionName in ProductionSeedCatalog.CollectionNames)
    {
        var path = Path.Combine(seedDir, $"{collectionName}.json");
        if (!File.Exists(path))
        {
            return $"Seed invalido: falta {collectionName}.json.";
        }
    }

    return null;
}

static string ResolveSeedDirectory(string[] args)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (args[i].Equals("--seed-dir", StringComparison.OrdinalIgnoreCase))
        {
            return Path.GetFullPath(args[i + 1]);
        }
    }

    var nextToExe = Path.Combine(AppContext.BaseDirectory, "seed-data");
    if (Directory.Exists(nextToExe))
    {
        return nextToExe;
    }

    return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "seed-data"));
}

static async Task EnsureDefaultUsersAsync(MongoDbContext context)
{
    await EnsureUserAsync(
        context,
        email: "admin@conmed.com",
        username: "admin",
        password: "ConmedAdmin2026!",
        role: UserRoles.Admin);

    await EnsureUserAsync(
        context,
        email: "supervisor@conmed.com",
        username: "supervisor",
        password: "ConmedSuper2026!",
        role: UserRoles.Supervisor);
}

static async Task EnsureUserAsync(
    MongoDbContext context,
    string email,
    string username,
    string password,
    string role)
{
    var existing = await context.Users
        .Find(user => user.Email == email)
        .FirstOrDefaultAsync();

    if (existing is not null)
    {
        return;
    }

    var now = DateTime.UtcNow;
    await context.Users.InsertOneAsync(new UserDocument
    {
        Id = ObjectId.GenerateNewId().ToString(),
        Username = username,
        Email = email,
        PasswordHash = PasswordHasher.CreateHash(password),
        Role = role,
        IsActive = true,
        CreatedAt = now,
        UpdatedAt = now,
    });

    Console.WriteLine($"Usuario inicial creado: {email}");
}

static string SerializeDocuments(IReadOnlyList<BsonDocument> documents)
{
    var array = new BsonArray(documents);
    return array.ToJson();
}

static List<BsonDocument> DeserializeDocuments(string json)
{
    if (string.IsNullOrWhiteSpace(json))
    {
        return [];
    }

    var array = BsonSerializer.Deserialize<BsonArray>(json);
    return array.Select(value => value.AsBsonDocument).ToList();
}

static FilterDefinition<BsonDocument> BuildExportFilter(string collectionName)
{
    if (!string.Equals(collectionName, MongoCollectionNames.Users, StringComparison.Ordinal))
    {
        return FilterDefinition<BsonDocument>.Empty;
    }

    return Builders<BsonDocument>.Filter.Nin(
        "email",
        ["test@conmed.com", "admin@conmed.com", "supervisor@conmed.com"]);
}
