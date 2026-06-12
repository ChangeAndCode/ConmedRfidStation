using ConMedRfid.Core.Legacy;

namespace ConMedRfid.Infrastructure.Services;

public sealed record PartConfigOption(
    string BackendPartNumber,
    string LegacyRfidPartNumber,
    string PartConfigId,
    string ReadingMode,
    string? Description,
    LegacyTagLifeConfig LifeConfig,
    IReadOnlyList<int> AuthCodeAdjustments,
    string DisplayLabel)
{
    public int InitialLifeMinutes => LifeConfig.InitialLifeMinutes;
    public int RemainingLifeMinutes => LifeConfig.RemainingLifeMinutes;
}

public sealed class PartConfigCatalogService
{
    private readonly PartConfigRepository _partConfigs;

    public PartConfigCatalogService(PartConfigRepository partConfigs)
    {
        _partConfigs = partConfigs;
    }

    public async Task<List<PartConfigOption>> LoadLegacyOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var configs = await _partConfigs.ListActiveLegacyAsync(cancellationToken);
        var options = new List<PartConfigOption>();

        foreach (var config in configs)
        {
            var mapping = LegacyPartMapping.Resolve(new LegacyPartMappingInput(
                config.PartNumber,
                config.UsesLegacyRfidPayload,
                config.LegacyRfidPartNumber,
                config.Id,
                config.ReadingMode));

            options.Add(new PartConfigOption(
                mapping.BackendPartNumber,
                mapping.LegacyRfidPartNumber,
                mapping.PartConfigId ?? config.Id,
                mapping.ReadingMode ?? config.ReadingMode,
                config.Description,
                ResolveLifeConfig(config),
                ResolveAuthCodeAdjustments(config),
                BuildDisplayLabel(mapping.BackendPartNumber, mapping.LegacyRfidPartNumber)));
        }

        return options
            .OrderBy(option => option.LegacyRfidPartNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(option => option.BackendPartNumber, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<ResolvedLegacyPartMapping> ResolveMappingAsync(
        string backendPartNumber,
        CancellationToken cancellationToken = default) =>
        await _partConfigs.ResolveLegacyMappingAsync(backendPartNumber, cancellationToken);

    public async Task<(LegacyTagLifeConfig LifeConfig, IReadOnlyList<int> AuthCodeAdjustments)> ResolveProgrammingConfigAsync(
        PartConfigOption option,
        CancellationToken cancellationToken = default)
    {
        var config = await _partConfigs.FindActiveByPartNumberAsync(option.BackendPartNumber, cancellationToken)
            ?? throw new InvalidOperationException(
                $"No existe una configuracion activa para el numero de parte {option.BackendPartNumber}.");

        return (ResolveLifeConfig(config), ResolveAuthCodeAdjustments(config));
    }

    private static LegacyTagLifeConfig ResolveLifeConfig(Documents.PartConfigDocument config)
    {
        if (config.InitialFilterLifeMinutes is not int initialLifeMinutes)
        {
            throw new InvalidOperationException(
                $"La configuracion {config.PartNumber} no tiene initialFilterLifeMinutes en MongoDB.");
        }

        var remainingLifeMinutes = config.RemainingFilterLifeMinutes ?? initialLifeMinutes;
        var multiplier = config.LifeMultiplier == 4 ? 4 : 2;

        return new LegacyTagLifeConfig(initialLifeMinutes, remainingLifeMinutes, multiplier);
    }

    private static IReadOnlyList<int> ResolveAuthCodeAdjustments(Documents.PartConfigDocument config) =>
        config.AuthCodeAdjustments ?? [];

    private static string BuildDisplayLabel(string backendPartNumber, string legacyRfidPartNumber) =>
        string.Equals(backendPartNumber, legacyRfidPartNumber, StringComparison.OrdinalIgnoreCase)
            ? legacyRfidPartNumber
            : $"{legacyRfidPartNumber} ({backendPartNumber})";
}
