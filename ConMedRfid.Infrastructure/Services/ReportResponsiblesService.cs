using ConMedRfid.Core.Catalog;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class ReportResponsiblesService
{
    private readonly MongoDbContext _context;

    public ReportResponsiblesService(MongoDbContext context)
    {
        _context = context;
    }

    public async Task<ReportResponsiblesSettings> GetSettingsAsync(
        CancellationToken cancellationToken = default)
    {
        var configured = await _context.ReportResponsibles
            .Find(settings => settings.SingletonKey == "global")
            .FirstOrDefaultAsync(cancellationToken);

        if (configured is null)
        {
            return new ReportResponsiblesSettings(false, string.Empty, string.Empty);
        }

        return new ReportResponsiblesSettings(
            true,
            configured.ManufacturingRepresentativeName,
            configured.QualityRepresentativeName);
    }

    public async Task<ReportResponsiblesSettings> UpdateSettingsAsync(
        string manufacturingRepresentativeName,
        string qualityRepresentativeName,
        CancellationToken cancellationToken = default)
    {
        var manufacturing = CatalogValidation.NormalizeRepresentativeName(
            manufacturingRepresentativeName,
            "manufacturingRepresentativeName");
        var quality = CatalogValidation.NormalizeRepresentativeName(
            qualityRepresentativeName,
            "qualityRepresentativeName");

        var now = DateTime.UtcNow;
        var update = Builders<ReportResponsiblesDocument>.Update
            .Set(settings => settings.ManufacturingRepresentativeName, manufacturing)
            .Set(settings => settings.QualityRepresentativeName, quality)
            .Set(settings => settings.UpdatedAt, now)
            .SetOnInsert(settings => settings.SingletonKey, "global")
            .SetOnInsert(settings => settings.CreatedAt, now);

        await _context.ReportResponsibles.UpdateOneAsync(
            Builders<ReportResponsiblesDocument>.Filter.Eq(settings => settings.SingletonKey, "global"),
            update,
            new UpdateOptions { IsUpsert = true },
            cancellationToken);

        return new ReportResponsiblesSettings(true, manufacturing, quality);
    }

    public async Task<ResolvedReportRepresentativeNames> ResolveRepresentativeNamesAsync(
        string? manufacturingOverride,
        string? qualityOverride,
        CancellationToken cancellationToken = default)
    {
        var configured = await _context.ReportResponsibles
            .Find(settings => settings.SingletonKey == "global")
            .FirstOrDefaultAsync(cancellationToken);

        var manufacturingSource = manufacturingOverride ?? configured?.ManufacturingRepresentativeName;
        var qualitySource = qualityOverride ?? configured?.QualityRepresentativeName;

        if (string.IsNullOrWhiteSpace(manufacturingSource))
        {
            throw new InvalidOperationException(
                "No hay responsable de manufactura configurado para generar el reporte");
        }

        if (string.IsNullOrWhiteSpace(qualitySource))
        {
            throw new InvalidOperationException(
                "No hay responsable de calidad configurado para generar el reporte");
        }

        return new ResolvedReportRepresentativeNames(
            CatalogValidation.NormalizeRepresentativeName(manufacturingSource, "manufacturingRepresentativeName"),
            CatalogValidation.NormalizeRepresentativeName(qualitySource, "qualityRepresentativeName"));
    }
}
