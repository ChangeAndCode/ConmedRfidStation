using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class ServiceOrderProgrammingService
{
    public const string ProgrammingCapacityExceededMessage =
        "La orden de servicio seleccionada ya alcanzo la cantidad objetivo de programacion";

    private readonly MongoDbContext _context;

    public ServiceOrderProgrammingService(MongoDbContext context)
    {
        _context = context;
    }

    public async Task<ServiceOrderProgress> GetProgressAsync(
        string serviceOrderId,
        int quantity,
        CancellationToken cancellationToken = default)
    {
        var records = await _context.ProgrammingRecords
            .Find(record => record.ServiceOrderId == serviceOrderId)
            .ToListAsync(cancellationToken);

        var reservedCount = records.Count(IsReservedStatus);
        var programmedCount = records.Count(IsProgrammedStatus);
        var verifiedCount = records.Count(record => record.Status == ProgrammingRecordStatuses.Verified);

        return new ServiceOrderProgress(
            reservedCount,
            programmedCount,
            verifiedCount,
            Math.Max(quantity - reservedCount, 0),
            Math.Max(quantity - programmedCount, 0),
            Math.Max(quantity - verifiedCount, 0));
    }

    public async Task<List<ServiceOrderDocument>> ListOpenByGtinAsync(
        string gtin,
        string readingMode,
        CancellationToken cancellationToken = default)
    {
        if (readingMode == ServiceOrderReadingModes.DoubleScan)
        {
            return await _context.ServiceOrders
                .Find(order =>
                    order.Gtin == gtin &&
                    order.ReadingMode == ServiceOrderReadingModes.DoubleScan &&
                    order.Status == ServiceOrderStatuses.Open)
                .SortByDescending(order => order.CreatedAt)
                .ThenBy(order => order.Folio)
                .ToListAsync(cancellationToken);
        }

        var partConfigs = await _context.PartConfigs
            .Find(config =>
                config.IsActive &&
                config.ExpectedGtin == gtin &&
                config.ReadingMode == ServiceOrderReadingModes.SingleScan)
            .ToListAsync(cancellationToken);

        var partNumbers = partConfigs
            .Select(config => config.PartNumber)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var filterBuilder = Builders<ServiceOrderDocument>.Filter;
        var filters = new List<FilterDefinition<ServiceOrderDocument>>
        {
            filterBuilder.Eq(order => order.ReadingMode, ServiceOrderReadingModes.SingleScan),
            filterBuilder.Eq(order => order.Status, ServiceOrderStatuses.Open),
            filterBuilder.Eq(order => order.Gtin, gtin),
        };

        if (partNumbers.Count > 0)
        {
            return await _context.ServiceOrders
                .Find(filterBuilder.And(
                    filterBuilder.Eq(order => order.ReadingMode, ServiceOrderReadingModes.SingleScan),
                    filterBuilder.Eq(order => order.Status, ServiceOrderStatuses.Open),
                    filterBuilder.Or(
                        filterBuilder.Eq(order => order.Gtin, gtin),
                        filterBuilder.In(order => order.PartNumber, partNumbers))))
                .SortByDescending(order => order.CreatedAt)
                .ThenBy(order => order.Folio)
                .ToListAsync(cancellationToken);
        }

        return await _context.ServiceOrders
            .Find(filterBuilder.And(filters))
            .SortByDescending(order => order.CreatedAt)
            .ThenBy(order => order.Folio)
            .ToListAsync(cancellationToken);
    }

    public Task<ServiceOrderDocument> ValidateManualAsync(
        string serviceOrderId,
        string partNumber,
        string? rfidProgram,
        CancellationToken cancellationToken = default) =>
        ValidateReadingModeAsync(
            serviceOrderId,
            ServiceOrderReadingModes.Manual,
            order =>
            {
                var normalizedPart = partNumber.Trim().ToUpperInvariant();
                if (!string.Equals(order.PartNumber, normalizedPart, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("El numero de parte no coincide con la orden de servicio");
                }

                if (!string.IsNullOrWhiteSpace(order.RfidProgram)
                    && !string.IsNullOrWhiteSpace(rfidProgram)
                    && !string.Equals(
                        order.RfidProgram,
                        rfidProgram.Trim().ToUpperInvariant(),
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "El RFID program del producto no coincide con la orden de servicio");
                }
            },
            cancellationToken);

    public Task<ServiceOrderDocument> ValidateSingleScanAsync(
        string serviceOrderId,
        string partNumber,
        string? rfidProgram,
        string gtin,
        CancellationToken cancellationToken = default) =>
        ValidateReadingModeAsync(
            serviceOrderId,
            ServiceOrderReadingModes.SingleScan,
            order =>
            {
                var normalizedPart = partNumber.Trim().ToUpperInvariant();
                if (!string.Equals(order.PartNumber, normalizedPart, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("El numero de parte no coincide con la orden de servicio");
                }

                if (!string.IsNullOrWhiteSpace(order.RfidProgram)
                    && !string.IsNullOrWhiteSpace(rfidProgram)
                    && !string.Equals(
                        order.RfidProgram,
                        rfidProgram.Trim().ToUpperInvariant(),
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "El RFID program del producto no coincide con la orden de servicio");
                }

                if (!string.IsNullOrWhiteSpace(order.Gtin)
                    && !string.Equals(order.Gtin, gtin.Trim(), StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("El GTIN del producto no coincide con la orden de servicio");
                }
            },
            cancellationToken);

    public Task<ServiceOrderDocument> ValidateDoubleScanAsync(
        string serviceOrderId,
        string gtin,
        string rfidProgram,
        CancellationToken cancellationToken = default) =>
        ValidateReadingModeAsync(
            serviceOrderId,
            ServiceOrderReadingModes.DoubleScan,
            order =>
            {
                if (!string.Equals(order.Gtin, gtin, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("El GTIN del producto no coincide con la orden de servicio");
                }

                if (!string.Equals(
                        order.RfidProgram,
                        rfidProgram.Trim().ToUpperInvariant(),
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "El RFID program del producto no coincide con la orden de servicio");
                }
            },
            cancellationToken);

    private async Task<ServiceOrderDocument> ValidateReadingModeAsync(
        string serviceOrderId,
        string expectedReadingMode,
        Action<ServiceOrderDocument> validateMatch,
        CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(serviceOrderId, out _))
        {
            throw new InvalidOperationException("El serviceOrderId no es valido");
        }

        var serviceOrder = await _context.ServiceOrders
            .Find(order => order.Id == serviceOrderId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("La orden de servicio seleccionada no existe");

        if (serviceOrder.Status != ServiceOrderStatuses.Open)
        {
            throw new InvalidOperationException(
                "La orden de servicio seleccionada no esta disponible para programacion");
        }

        if (serviceOrder.ReadingMode != expectedReadingMode)
        {
            throw new InvalidOperationException(
                expectedReadingMode switch
                {
                    ServiceOrderReadingModes.Manual =>
                        "La orden de servicio seleccionada no pertenece al flujo manual",
                    ServiceOrderReadingModes.SingleScan =>
                        "La orden de servicio seleccionada no pertenece al flujo single scan",
                    _ => "La orden de servicio seleccionada no pertenece al flujo de doble codigo",
                });
        }

        var pendingChangeRequests = await _context.ServiceOrderChangeRequests.CountDocumentsAsync(
            Builders<ServiceOrderChangeRequestDocument>.Filter.Where(request =>
                request.ServiceOrderId == serviceOrderId &&
                request.Status == ServiceOrderChangeRequestStatuses.Pending),
            cancellationToken: cancellationToken);

        if (pendingChangeRequests > 0)
        {
            throw new InvalidOperationException(
                "La orden de servicio seleccionada tiene una solicitud pendiente");
        }

        var progress = await GetProgressAsync(serviceOrderId, serviceOrder.Quantity, cancellationToken);
        if (progress.ReservedCount >= serviceOrder.Quantity)
        {
            throw new InvalidOperationException(ProgrammingCapacityExceededMessage);
        }

        validateMatch(serviceOrder);
        return serviceOrder;
    }

    private static bool IsReservedStatus(ProgrammingRecordDocument record) =>
        record.Status is ProgrammingRecordStatuses.Captured
            or ProgrammingRecordStatuses.Programmed
            or ProgrammingRecordStatuses.Verified;

    private static bool IsProgrammedStatus(ProgrammingRecordDocument record) =>
        record.Status is ProgrammingRecordStatuses.Programmed
            or ProgrammingRecordStatuses.Verified;
}
