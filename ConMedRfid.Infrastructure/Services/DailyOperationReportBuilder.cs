using System.Globalization;
using ConMedRfid.Infrastructure.Documents;

namespace ConMedRfid.Infrastructure.Services;

public static class DailyOperationReportBuilder
{
    public static string DescribePeriod(VerificationReportListFilters filters)
    {
        if (filters.CreatedOn is DateOnly day)
        {
            return day.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture);
        }

        var from = filters.CreatedFrom;
        var to = filters.CreatedTo;
        if (from is not null && to is not null)
        {
            return $"{from:dd/MM/yyyy} - {to:dd/MM/yyyy}";
        }

        if (from is not null)
        {
            return $"Desde {from:dd/MM/yyyy}";
        }

        if (to is not null)
        {
            return $"Hasta {to:dd/MM/yyyy}";
        }

        return DateOnly.FromDateTime(DateTime.Now).ToString("dd/MM/yyyy", CultureInfo.CurrentCulture);
    }

    public static VerificationReportListFilters WithDefaultToday(VerificationReportListFilters filters)
    {
        if (filters.CreatedOn is not null || filters.CreatedFrom is not null || filters.CreatedTo is not null)
        {
            return filters;
        }

        return filters with { CreatedOn = DateOnly.FromDateTime(DateTime.Now) };
    }

    public static IReadOnlyList<DailyOperationReportLine> BuildLines(IEnumerable<VerificationReportDocument> reports) =>
        reports
            .OrderBy(report => report.PartNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(report => report.ServiceOrderFolio, StringComparer.OrdinalIgnoreCase)
            .Select(report => new DailyOperationReportLine(
                report.ServiceOrderFolio,
                report.PartNumber,
                report.Lot,
                report.ManufactureDate,
                report.Quantity,
                FormatStatus(report.Status),
                ResolveSupervisor(report),
                report.CreatedAt?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) ?? string.Empty))
            .ToList();

    public static IReadOnlyList<DailyOperationPartSummary> BuildPartSummaries(
        IEnumerable<VerificationReportDocument> reports) =>
        reports
            .GroupBy(report => report.PartNumber, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new DailyOperationPartSummary(
                group.Key,
                group.Count(),
                group.Sum(report => report.Quantity)))
            .ToList();

    private static string ResolveSupervisor(VerificationReportDocument report) =>
        report.GeneratedByUsername
        ?? report.ManufacturingRepresentativeName
        ?? string.Empty;

    private static string FormatStatus(string status) =>
        status switch
        {
            VerificationReportStatuses.Generated => "Generado",
            VerificationReportStatuses.PrintInterrupted => "Impresion interrumpida",
            VerificationReportStatuses.Printed => "Impreso",
            VerificationReportStatuses.Reprinted => "Reimpreso",
            _ => status,
        };
}

public sealed record DailyOperationReportLine(
    string Folio,
    string PartNumber,
    string Lot,
    string ManufactureDate,
    int Quantity,
    string StatusDisplay,
    string Supervisor,
    string GeneratedAtDisplay);

public sealed record DailyOperationPartSummary(
    string PartNumber,
    int OrderCount,
    int TotalQuantity);
