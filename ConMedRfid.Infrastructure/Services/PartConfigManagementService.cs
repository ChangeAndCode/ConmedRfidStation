using ConMedRfid.Core.Catalog;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class PartConfigManagementService
{
    private readonly MongoDbContext _context;
    private readonly GtinCatalogService _gtins;
    private readonly RfidProgramCatalogService _rfidPrograms;

    public PartConfigManagementService(MongoDbContext context)
    {
        _context = context;
        _gtins = new GtinCatalogService(context);
        _rfidPrograms = new RfidProgramCatalogService(context);
    }

    public async Task<List<PartConfigDocument>> ListAsync(
        PartConfigListFilters filters,
        CancellationToken cancellationToken = default)
    {
        var filterBuilder = Builders<PartConfigDocument>.Filter;
        var clauses = new List<FilterDefinition<PartConfigDocument>>();

        if (!string.IsNullOrWhiteSpace(filters.ReadingMode))
        {
            clauses.Add(filterBuilder.Eq(
                config => config.ReadingMode,
                CatalogValidation.NormalizeReadingMode(filters.ReadingMode)));
        }

        if (filters.IsActive is bool isActive)
        {
            clauses.Add(filterBuilder.Eq(config => config.IsActive, isActive));
        }

        if (!string.IsNullOrWhiteSpace(filters.PartNumber))
        {
            clauses.Add(filterBuilder.Eq(
                config => config.PartNumber,
                CatalogValidation.NormalizePartNumber(filters.PartNumber)));
        }

        var filter = clauses.Count > 0 ? filterBuilder.And(clauses) : filterBuilder.Empty;

        return await _context.PartConfigs
            .Find(filter)
            .SortBy(config => config.PartNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<PartConfigDocument> CreateAsync(
        PartConfigMutationInput input,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var document = ApplyMutation(new PartConfigDocument
        {
            Id = ObjectId.GenerateNewId().ToString(),
            UsesLegacyRfidPayload = false,
            CreatedAt = now,
            UpdatedAt = now,
        }, input);

        ValidatePartConfig(document);
        await ValidateCatalogReferencesAsync(document, cancellationToken);

        try
        {
            await _context.PartConfigs.InsertOneAsync(document, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new InvalidOperationException("Ya existe una configuracion para ese numero de parte");
        }

        if (!string.IsNullOrWhiteSpace(document.RfidProgram))
        {
            await _rfidPrograms.EnsureCatalogEntryAsync(document.RfidProgram, cancellationToken);
        }

        return document;
    }

    public async Task<PartConfigDocument> UpdateAsync(
        string id,
        PartConfigMutationInput input,
        CancellationToken cancellationToken = default)
    {
        var existing = await FindByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("Configuracion de numero de parte no encontrada");

        var document = CloneDocument(existing);
        document = ApplyMutation(document, input);
        ValidatePartConfig(document);
        await ValidateCatalogReferencesAsync(document, cancellationToken);

        document.UpdatedAt = DateTime.UtcNow;
        await _context.PartConfigs.ReplaceOneAsync(
            config => config.Id == id,
            document,
            cancellationToken: cancellationToken);

        if (!string.IsNullOrWhiteSpace(document.RfidProgram))
        {
            await _rfidPrograms.EnsureCatalogEntryAsync(document.RfidProgram, cancellationToken);
        }

        return document;
    }

    public async Task<PartConfigDocument> DeactivateAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var document = await FindByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("Configuracion de numero de parte no encontrada");

        document.IsActive = false;
        document.UpdatedAt = DateTime.UtcNow;
        await _context.PartConfigs.ReplaceOneAsync(
            config => config.Id == id,
            document,
            cancellationToken: cancellationToken);

        return document;
    }

    public async Task DeletePermanentAsync(string id, CancellationToken cancellationToken = default)
    {
        var result = await _context.PartConfigs.DeleteOneAsync(
            config => config.Id == id,
            cancellationToken);

        if (result.DeletedCount == 0)
        {
            throw new InvalidOperationException("Configuracion de numero de parte no encontrada");
        }
    }

    private static PartConfigDocument ApplyMutation(
        PartConfigDocument target,
        PartConfigMutationInput input)
    {
        target.PartNumber = CatalogValidation.NormalizePartNumber(input.PartNumber);
        target.ReadingMode = CatalogValidation.NormalizeReadingMode(input.ReadingMode);
        target.IsActive = input.IsActive;
        target.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        target.RfidProgram = CatalogValidation.NormalizeOptionalRfidProgram(input.RfidProgram);
        target.ExpectedGtin = CatalogValidation.NormalizeOptionalGtin(input.ExpectedGtin);
        target.ExpectedLotLength = input.ExpectedLotLength;
        return target;
    }

    private static PartConfigDocument CloneDocument(PartConfigDocument source) =>
        new()
        {
            Id = source.Id,
            PartNumber = source.PartNumber,
            Description = source.Description,
            ReadingMode = source.ReadingMode,
            RfidProgram = source.RfidProgram,
            UsesLegacyRfidPayload = source.UsesLegacyRfidPayload,
            LegacyRfidPartNumber = source.LegacyRfidPartNumber,
            InitialFilterLifeMinutes = source.InitialFilterLifeMinutes,
            RemainingFilterLifeMinutes = source.RemainingFilterLifeMinutes,
            LifeMultiplier = source.LifeMultiplier,
            AuthCodeAdjustments = source.AuthCodeAdjustments?.ToList(),
            ExpectedGtin = source.ExpectedGtin,
            ExpectedLotLength = source.ExpectedLotLength,
            IsActive = source.IsActive,
            CreatedAt = source.CreatedAt,
            UpdatedAt = source.UpdatedAt,
        };

    private static void ValidatePartConfig(PartConfigDocument config)
    {
        if (config.ReadingMode == ServiceOrderReadingModes.DoubleScan)
        {
            if (string.IsNullOrWhiteSpace(config.RfidProgram))
            {
                throw new InvalidOperationException("double_scan requiere rfidProgram");
            }

            if (string.IsNullOrWhiteSpace(config.ExpectedGtin))
            {
                throw new InvalidOperationException("double_scan requiere expectedGtin");
            }

            if (config.ExpectedLotLength is not int or <= 0)
            {
                throw new InvalidOperationException("double_scan requiere expectedLotLength");
            }
        }

        if (config.UsesLegacyRfidPayload)
        {
            if (string.IsNullOrWhiteSpace(config.LegacyRfidPartNumber))
            {
                throw new InvalidOperationException("usesLegacyRfidPayload requiere legacyRfidPartNumber");
            }

            if (config.InitialFilterLifeMinutes is not int)
            {
                throw new InvalidOperationException("usesLegacyRfidPayload requiere initialFilterLifeMinutes");
            }

            config.RfidProgram ??= config.LegacyRfidPartNumber.ToUpperInvariant();
        }
        else if (!string.IsNullOrWhiteSpace(config.LegacyRfidPartNumber))
        {
            throw new InvalidOperationException("legacyRfidPartNumber requiere usesLegacyRfidPayload = true");
        }
        else
        {
            config.InitialFilterLifeMinutes = null;
            config.RemainingFilterLifeMinutes = null;
            config.LifeMultiplier = null;
            config.AuthCodeAdjustments = null;
        }
    }

    private async Task ValidateCatalogReferencesAsync(
        PartConfigDocument config,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(config.ExpectedGtin)
            && await _gtins.FindActiveByValueAsync(config.ExpectedGtin, cancellationToken) is null)
        {
            throw new InvalidOperationException("El GTIN seleccionado no existe o no esta activo");
        }

        if (!string.IsNullOrWhiteSpace(config.RfidProgram)
            && await _rfidPrograms.FindActiveByValueAsync(config.RfidProgram, cancellationToken) is null)
        {
            throw new InvalidOperationException("El RFID program seleccionado no existe o no esta activo");
        }
    }

    private async Task<PartConfigDocument?> FindByIdAsync(string id, CancellationToken cancellationToken) =>
        await _context.PartConfigs.Find(config => config.Id == id).FirstOrDefaultAsync(cancellationToken);
}
