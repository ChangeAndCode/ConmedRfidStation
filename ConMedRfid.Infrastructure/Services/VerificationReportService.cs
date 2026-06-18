using ConMedRfid.Core.Catalog;
using ConMedRfid.Core.Legacy;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class VerificationReportService
{
    public const string AlreadyExistsMessage = "La orden de servicio ya tiene un reporte de verificacion generado";
    public const string NotFoundMessage = "Reporte de verificacion no encontrado";

    private readonly MongoDbContext _context;
    private readonly ServiceOrderRepository _orders;
    private readonly ProgrammingRecordRepository _programmingRecords;
    private readonly ServiceOrderProgrammingService _programming;

    public VerificationReportService(MongoDbContext context)
    {
        _context = context;
        _orders = new ServiceOrderRepository(context);
        _programmingRecords = new ProgrammingRecordRepository(context);
        _programming = new ServiceOrderProgrammingService(context);
    }

    public static string ResolveOrderSupervisorName(ServiceOrderDocument order)
    {
        var username = order.CreatedByUsername?.Trim();
        if (string.IsNullOrWhiteSpace(username))
        {
            throw new InvalidOperationException(
                "La orden no tiene registrado el supervisor que la creo; no se puede generar el reporte");
        }

        return CatalogValidation.NormalizeRepresentativeName(username, "supervisor");
    }

    public async Task<List<ServiceOrderReportEligibility>> ListOrdersEligibleForReportAsync(
        CancellationToken cancellationToken = default)
    {
        var closedOrders = await _orders.ListAsync(
            new ServiceOrderListFilters(Status: ServiceOrderStatuses.Closed),
            cancellationToken);
        var result = new List<ServiceOrderReportEligibility>();

        foreach (var order in closedOrders)
        {
            var progress = await _programming.GetProgressAsync(order.Id, order.Quantity, cancellationToken);
            if (progress.RemainingToVerify > 0)
            {
                continue;
            }

            var existingReport = await GetByServiceOrderIdAsync(order.Id, cancellationToken);
            result.Add(new ServiceOrderReportEligibility(order, progress, existingReport));
        }

        return result
            .OrderByDescending(item => item.Order.CreatedAt ?? DateTime.MinValue)
            .ThenByDescending(item => item.Order.Folio, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<List<VerificationReportDocument>> ListAsync(
        VerificationReportListFilters filters,
        CancellationToken cancellationToken = default)
    {
        var filterBuilder = Builders<VerificationReportDocument>.Filter;
        var clauses = new List<FilterDefinition<VerificationReportDocument>>();

        if (!string.IsNullOrWhiteSpace(filters.ServiceOrderId))
        {
            clauses.Add(filterBuilder.Eq(report => report.ServiceOrderId, filters.ServiceOrderId.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(filters.ServiceOrderFolio))
        {
            clauses.Add(filterBuilder.Eq(report => report.ServiceOrderFolio, filters.ServiceOrderFolio.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(filters.Status))
        {
            clauses.Add(filterBuilder.Eq(report => report.Status, filters.Status.Trim().ToLowerInvariant()));
        }

        if (!string.IsNullOrWhiteSpace(filters.PartNumber))
        {
            clauses.Add(filterBuilder.Eq(
                report => report.PartNumber,
                filters.PartNumber.Trim().ToUpperInvariant()));
        }

        if (TryBuildCreatedAtFilter(filters, out var createdAtFilter))
        {
            clauses.Add(createdAtFilter);
        }

        var filter = clauses.Count > 0 ? filterBuilder.And(clauses) : filterBuilder.Empty;

        var reports = await _context.VerificationReports
            .Find(filter)
            .SortByDescending(report => report.CreatedAt)
            .ToListAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(filters.Shift))
        {
            return reports;
        }

        return reports
            .Where(report => ReportShiftFilter.Matches(report.CreatedAt, filters.Shift))
            .ToList();
    }

    private static bool TryBuildCreatedAtFilter(
        VerificationReportListFilters filters,
        out FilterDefinition<VerificationReportDocument> createdAtFilter)
    {
        var filterBuilder = Builders<VerificationReportDocument>.Filter;

        if (filters.CreatedOn is DateOnly day)
        {
            var (startUtc, endUtc) = ToLocalDayUtcRange(day, day);
            createdAtFilter = filterBuilder.Gte(report => report.CreatedAt, startUtc)
                & filterBuilder.Lt(report => report.CreatedAt, endUtc);
            return true;
        }

        if (filters.CreatedFrom is null && filters.CreatedTo is null)
        {
            createdAtFilter = filterBuilder.Empty;
            return false;
        }

        var from = filters.CreatedFrom ?? filters.CreatedTo!.Value;
        var to = filters.CreatedTo ?? filters.CreatedFrom!.Value;
        if (to < from)
        {
            (from, to) = (to, from);
        }

        var (rangeStartUtc, rangeEndUtc) = ToLocalDayUtcRange(from, to);
        createdAtFilter = filterBuilder.Gte(report => report.CreatedAt, rangeStartUtc)
            & filterBuilder.Lt(report => report.CreatedAt, rangeEndUtc);
        return true;
    }

    private static (DateTime StartUtc, DateTime EndUtc) ToLocalDayUtcRange(DateOnly from, DateOnly to)
    {
        var startLocal = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local);
        var endLocal = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local);
        return (startLocal.ToUniversalTime(), endLocal.ToUniversalTime());
    }

    public Task<VerificationReportDocument?> GetByIdAsync(
        string id,
        CancellationToken cancellationToken = default) =>
        _context.VerificationReports
            .Find(report => report.Id == id)
            .FirstOrDefaultAsync(cancellationToken)!;

    public Task<VerificationReportDocument?> GetByServiceOrderIdAsync(
        string serviceOrderId,
        CancellationToken cancellationToken = default) =>
        _context.VerificationReports
            .Find(report => report.ServiceOrderId == serviceOrderId)
            .FirstOrDefaultAsync(cancellationToken)!;

    public Task<List<PrintInterruptionDocument>> ListPrintInterruptionsAsync(
        CancellationToken cancellationToken = default) =>
        _context.PrintInterruptions
            .Find(FilterDefinition<PrintInterruptionDocument>.Empty)
            .SortBy(interruption => interruption.Title)
            .ToListAsync(cancellationToken);

    public static VerificationReportAvailableActions GetAvailableActions(string status) =>
        status switch
        {
            VerificationReportStatuses.Generated => new VerificationReportAvailableActions(
                CanMarkPrinted: true,
                CanMarkPrintInterrupted: true,
                CanReprint: false),
            VerificationReportStatuses.PrintInterrupted => new VerificationReportAvailableActions(
                CanMarkPrinted: true,
                CanMarkPrintInterrupted: false,
                CanReprint: false),
            VerificationReportStatuses.Printed => new VerificationReportAvailableActions(
                CanMarkPrinted: false,
                CanMarkPrintInterrupted: false,
                CanReprint: true),
            _ => new VerificationReportAvailableActions(
                CanMarkPrinted: false,
                CanMarkPrintInterrupted: false,
                CanReprint: true),
        };

    public async Task<VerificationReportSummary> GetSummaryForServiceOrderAsync(
        string serviceOrderId,
        CancellationToken cancellationToken = default)
    {
        var order = await _orders.FindByIdAsync(serviceOrderId, cancellationToken);
        if (order is null)
        {
            return new VerificationReportSummary(false, false, null, null, null);
        }

        var progress = await _programming.GetProgressAsync(order.Id, order.Quantity, cancellationToken);
        var report = await GetByServiceOrderIdAsync(serviceOrderId, cancellationToken);
        var exists = report is not null;
        var canGenerate = !exists
            && order.Status == ServiceOrderStatuses.Closed
            && progress.RemainingToVerify == 0;

        return new VerificationReportSummary(
            exists,
            canGenerate,
            report?.Id,
            report?.Status,
            report is null ? null : GetAvailableActions(report.Status));
    }

    public async Task<VerificationReportDocument> CreateAsync(
        CreateVerificationReportInput input,
        CancellationToken cancellationToken = default)
    {
        if (await ExistsForServiceOrderAsync(input.ServiceOrderId, cancellationToken))
        {
            throw new InvalidOperationException(AlreadyExistsMessage);
        }

        var serviceOrder = await _orders.FindByIdAsync(input.ServiceOrderId, cancellationToken)
            ?? throw new InvalidOperationException("La orden de servicio asociada no existe");

        if (serviceOrder.Status != ServiceOrderStatuses.Closed)
        {
            throw new InvalidOperationException("La orden de servicio debe estar cerrada para generar el reporte");
        }

        var progress = await _programming.GetProgressAsync(
            input.ServiceOrderId,
            serviceOrder.Quantity,
            cancellationToken);

        if (progress.VerifiedCount != serviceOrder.Quantity)
        {
            throw new InvalidOperationException("La orden de servicio aun no completa todas sus verificaciones");
        }

        var verifiedRecords = await _programmingRecords.ListVerifiedByServiceOrderAsync(
            input.ServiceOrderId,
            cancellationToken);

        if (verifiedRecords.Count != serviceOrder.Quantity)
        {
            throw new InvalidOperationException(
                "La cantidad de registros verificados no coincide con la cantidad de la orden");
        }

        var header = BuildHeader(verifiedRecords);
        var supervisorName = ResolveOrderSupervisorName(serviceOrder);

        var now = DateTime.UtcNow;
        var report = new VerificationReportDocument
        {
            Id = ObjectId.GenerateNewId().ToString(),
            ServiceOrderId = input.ServiceOrderId,
            ServiceOrderFolio = serviceOrder.Folio,
            ServiceOrderReadingMode = serviceOrder.ReadingMode,
            Quantity = serviceOrder.Quantity,
            PartNumber = header.PartNumber,
            Lot = header.Lot,
            ManufactureDate = header.ManufactureDate,
            ManufacturingRepresentativeName = supervisorName,
            QualityRepresentativeName = supervisorName,
            Rows = BuildRows(verifiedRecords),
            Status = VerificationReportStatuses.Generated,
            History =
            [
                BuildHistoryEvent(
                    VerificationReportHistoryEventTypes.Generated,
                    input.Actor),
            ],
            GeneratedByUserId = input.Actor?.UserId ?? serviceOrder.CreatedByUserId,
            GeneratedByUsername = input.Actor?.Username ?? serviceOrder.CreatedByUsername,
            CreatedAt = now,
            UpdatedAt = now,
        };

        try
        {
            await _context.VerificationReports.InsertOneAsync(report, cancellationToken: cancellationToken);
            return report;
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new InvalidOperationException(AlreadyExistsMessage);
        }
    }

    public async Task<VerificationReportDocument> MarkPrintInterruptedAsync(
        UpdateVerificationReportStatusInput input,
        CancellationToken cancellationToken = default)
    {
        var report = await RequireReportAsync(input.VerificationReportId, cancellationToken);

        if (report.Status == VerificationReportStatuses.PrintInterrupted)
        {
            throw new InvalidOperationException("El reporte ya se encuentra marcado como impresion interrumpida");
        }

        if (report.Status is VerificationReportStatuses.Printed or VerificationReportStatuses.Reprinted)
        {
            throw new InvalidOperationException(
                "El reporte ya fue marcado como impreso; no puede marcarse como impresion interrumpida");
        }

        string? interruptionTitle = null;
        if (!string.IsNullOrWhiteSpace(input.PrintInterruptionId))
        {
            var interruption = await _context.PrintInterruptions
                .Find(item => item.Id == input.PrintInterruptionId)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("La interrupcion de impresion seleccionada no existe");

            interruptionTitle = interruption.Title;
        }

        report.Status = VerificationReportStatuses.PrintInterrupted;
        report.LastPrintInterruptedAt = DateTime.UtcNow;
        report.UpdatedAt = DateTime.UtcNow;
        report.History.Add(BuildHistoryEvent(
            VerificationReportHistoryEventTypes.PrintInterrupted,
            input.Actor,
            input.Notes,
            interruptionTitle));

        await ReplaceReportAsync(report, cancellationToken);
        await BlockServiceOrderForPrintInterruptionAsync(report.ServiceOrderId, cancellationToken);

        return report;
    }

    public async Task<VerificationReportDocument> MarkAsPrintedAsync(
        UpdateVerificationReportStatusInput input,
        CancellationToken cancellationToken = default)
    {
        var report = await RequireReportAsync(input.VerificationReportId, cancellationToken);
        var source = input.Source ?? VerificationReportActionSources.AuthenticatedDashboard;

        if (report.Status == VerificationReportStatuses.Printed)
        {
            throw new InvalidOperationException("El reporte ya fue marcado como impreso");
        }

        if (report.Status == VerificationReportStatuses.Reprinted)
        {
            throw new InvalidOperationException(
                "El reporte ya fue reimpreso; no puede marcarse nuevamente como impresion inicial");
        }

        if (source == VerificationReportActionSources.PublicStation
            && report.Status == VerificationReportStatuses.PrintInterrupted)
        {
            throw new InvalidOperationException(
                "El reporte con impresion interrumpida debe completarse desde el dashboard del supervisor");
        }

        report.Status = VerificationReportStatuses.Printed;
        report.LastPrintedAt = DateTime.UtcNow;
        report.UpdatedAt = DateTime.UtcNow;
        report.History.Add(BuildHistoryEvent(
            VerificationReportHistoryEventTypes.Printed,
            input.Actor,
            input.Notes));

        await ReplaceReportAsync(report, cancellationToken);
        await CloseServiceOrderAfterPrintedAsync(report.ServiceOrderId, cancellationToken);

        return report;
    }

    public async Task<VerificationReportDocument> ReprintAsync(
        UpdateVerificationReportStatusInput input,
        CancellationToken cancellationToken = default)
    {
        var report = await RequireReportAsync(input.VerificationReportId, cancellationToken);

        if (report.Status is VerificationReportStatuses.Generated or VerificationReportStatuses.PrintInterrupted)
        {
            throw new InvalidOperationException("El reporte debe marcarse como impreso antes de reimprimirlo");
        }

        report.Status = VerificationReportStatuses.Reprinted;
        report.LastReprintedAt = DateTime.UtcNow;
        report.UpdatedAt = DateTime.UtcNow;
        report.History.Add(BuildHistoryEvent(
            VerificationReportHistoryEventTypes.Reprinted,
            input.Actor,
            input.Notes));

        await ReplaceReportAsync(report, cancellationToken);
        return report;
    }

    private async Task<bool> ExistsForServiceOrderAsync(
        string serviceOrderId,
        CancellationToken cancellationToken)
    {
        var count = await _context.VerificationReports.CountDocumentsAsync(
            Builders<VerificationReportDocument>.Filter.Eq(report => report.ServiceOrderId, serviceOrderId),
            cancellationToken: cancellationToken);

        return count > 0;
    }

    private async Task<VerificationReportDocument> RequireReportAsync(
        string id,
        CancellationToken cancellationToken)
    {
        return await GetByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException(NotFoundMessage);
    }

    private Task ReplaceReportAsync(
        VerificationReportDocument report,
        CancellationToken cancellationToken)
    {
        report.UpdatedAt = DateTime.UtcNow;
        return _context.VerificationReports.ReplaceOneAsync(
            existing => existing.Id == report.Id,
            report,
            cancellationToken: cancellationToken);
    }

    private async Task BlockServiceOrderForPrintInterruptionAsync(
        string serviceOrderId,
        CancellationToken cancellationToken)
    {
        var order = await _orders.FindByIdAsync(serviceOrderId, cancellationToken)
            ?? throw new InvalidOperationException("La orden de servicio asociada no existe");

        if (order.Status == ServiceOrderStatuses.Blocked)
        {
            return;
        }

        if (order.Status != ServiceOrderStatuses.Closed)
        {
            throw new InvalidOperationException(
                "La orden de servicio asociada no tiene un estado valido para marcar la impresion como interrumpida");
        }

        order.Status = ServiceOrderStatuses.Blocked;
        await _orders.ReplaceAsync(order, cancellationToken);
    }

    private async Task CloseServiceOrderAfterPrintedAsync(
        string serviceOrderId,
        CancellationToken cancellationToken)
    {
        var order = await _orders.FindByIdAsync(serviceOrderId, cancellationToken)
            ?? throw new InvalidOperationException("La orden de servicio asociada no existe");

        if (order.Status == ServiceOrderStatuses.Closed)
        {
            return;
        }

        if (order.Status != ServiceOrderStatuses.Blocked)
        {
            throw new InvalidOperationException(
                "La orden de servicio asociada no tiene un estado valido para completar la impresion");
        }

        order.Status = ServiceOrderStatuses.Closed;
        await _orders.ReplaceAsync(order, cancellationToken);
    }

    private static (string PartNumber, string Lot, string ManufactureDate) BuildHeader(
        IReadOnlyList<ProgrammingRecordDocument> records)
    {
        if (records.Count == 0)
        {
            throw new InvalidOperationException("No hay registros verificados para generar el reporte");
        }

        var header = (
            RequireField(records[0], record => record.PartNumber, "partNumber"),
            RequireField(records[0], record => record.Lot, "lot"),
            RequireField(records[0], record => record.ManufactureDate, "manufactureDate"));

        foreach (var record in records.Skip(1))
        {
            var partNumber = RequireField(record, item => item.PartNumber, "partNumber");
            var lot = RequireField(record, item => item.Lot, "lot");
            var manufactureDate = RequireField(record, item => item.ManufactureDate, "manufactureDate");

            if (partNumber != header.Item1 || lot != header.Item2 || manufactureDate != header.Item3)
            {
                throw new InvalidOperationException(
                    "La orden contiene multiples numeros de parte, lotes o fechas de manufactura y no puede generar un solo reporte");
            }
        }

        return header;
    }

    private static List<VerificationReportRowDocument> BuildRows(
        IReadOnlyList<ProgrammingRecordDocument> records)
    {
        var rows = new List<VerificationReportRowDocument>();

        foreach (var record in records)
        {
            var programmedAt = record.ProgrammedAt ?? record.CreatedAt
                ?? throw new InvalidOperationException(
                    "No se puede generar el reporte porque faltan fechas de programacion o verificacion");

            var verifiedAt = record.VerifiedAt
                ?? throw new InvalidOperationException(
                    "No se puede generar el reporte porque faltan fechas de programacion o verificacion");

            var labelSerial = ResolveLabelSerial(record);
            if (string.IsNullOrWhiteSpace(labelSerial))
            {
                throw new InvalidOperationException(
                    "No se puede generar el reporte porque falta el serial de etiqueta en un registro verificado");
            }

            rows.Add(new VerificationReportRowDocument
            {
                ProgrammingRecordId = record.Id,
                LabelSerial = labelSerial,
                ProgrammedAt = programmedAt,
                VerifiedAt = verifiedAt,
            });
        }

        return rows;
    }

    private static string ResolveLabelSerial(ProgrammingRecordDocument record)
    {
        var authCode = record.ProgrammingData?.Rfid?.AuthCode;
        if (!string.IsNullOrWhiteSpace(authCode))
        {
            return authCode.Trim().ToUpperInvariant();
        }

        if (!string.IsNullOrWhiteSpace(record.VerificationData?.RfidPayloadText))
        {
            return LegacyTagCodec.DecodePayload(record.VerificationData.RfidPayloadText).AuthCode;
        }

        return string.Empty;
    }

    private static string RequireField(
        ProgrammingRecordDocument record,
        Func<ProgrammingRecordDocument, string?> selector,
        string fieldName)
    {
        var value = selector(record);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"No se puede generar el reporte porque falta {fieldName} en al menos un registro verificado");
        }

        return value;
    }

    private static VerificationReportHistoryEventDocument BuildHistoryEvent(
        string type,
        AuthActor? actor,
        string? notes = null,
        string? interruptionTitle = null) =>
        new()
        {
            Type = type,
            OccurredAt = DateTime.UtcNow,
            PerformedByUserId = actor?.UserId,
            PerformedByUsername = actor?.Username,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            InterruptionTitle = interruptionTitle,
        };
}
