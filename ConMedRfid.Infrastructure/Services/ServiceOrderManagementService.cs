using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class ServiceOrderManagementService
{
    public const string QuantityBelowProgressMessage =
        "La cantidad no puede ser menor a la cantidad ya capturada, programada o verificada en la orden de servicio";

    private readonly MongoDbContext _context;
    private readonly ServiceOrderRepository _orders;
    private readonly PartConfigRepository _partConfigs;
    private readonly CatalogRepository _catalog;
    private readonly ServiceOrderProgrammingService _programming;

    public ServiceOrderManagementService(MongoDbContext context)
    {
        _context = context;
        _orders = new ServiceOrderRepository(context);
        _partConfigs = new PartConfigRepository(context);
        _catalog = new CatalogRepository(context);
        _programming = new ServiceOrderProgrammingService(context);
    }

    public Task<List<ServiceOrderWithProgress>> ListWithProgressAsync(
        ServiceOrderListFilters filters,
        CancellationToken cancellationToken = default) =>
        MapWithProgressAsync(_orders.ListAsync(filters, cancellationToken), cancellationToken);

    public async Task<List<ServiceOrderProgrammingOption>> ListAvailableForProgrammingAsync(
        CancellationToken cancellationToken = default)
    {
        var openOrders = await _orders.ListOpenAsync(cancellationToken);
        var result = new List<ServiceOrderProgrammingOption>();

        foreach (var order in openOrders)
        {
            var progress = await _programming.GetProgressAsync(order.Id, order.Quantity, cancellationToken);
            if (progress.RemainingToCapture > 0)
            {
                result.Add(new ServiceOrderProgrammingOption
                {
                    Order = order,
                    Progress = progress,
                });
            }
        }

        return result;
    }

    public async Task<ServiceOrderWithProgress?> GetWithProgressAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var order = await _orders.FindByIdAsync(id, cancellationToken);
        if (order is null)
        {
            return null;
        }

        var progress = await _programming.GetProgressAsync(order.Id, order.Quantity, cancellationToken);
        return new ServiceOrderWithProgress(order, progress);
    }

    public async Task<ServiceOrderDocument> CreateAsync(
        CreateServiceOrderInput input,
        AuthActor? actor = null,
        CancellationToken cancellationToken = default)
    {
        RoleAuthorization.EnsureSupervisor(actor);

        if (input.Quantity <= 0)
        {
            throw new InvalidOperationException("La cantidad debe ser mayor a cero");
        }

        var catalog = await ValidateCatalogReferencesAsync(
            input.ReadingMode,
            input.PartNumber,
            input.Gtin,
            input.RfidProgram,
            cancellationToken);

        var now = DateTime.UtcNow;
        var order = new ServiceOrderDocument
        {
            Id = ObjectId.GenerateNewId().ToString(),
            ReadingMode = catalog.ReadingMode,
            PartNumber = catalog.PartNumber,
            Gtin = catalog.Gtin,
            RfidProgram = catalog.RfidProgram,
            ExpectedLot = NormalizeOptionalCaptureField(input.ExpectedLot),
            ExpectedManufactureDate = NormalizeOptionalCaptureField(input.ExpectedManufactureDate),
            Quantity = input.Quantity,
            Status = ServiceOrderStatuses.Open,
            Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(),
            CreatedAt = now,
            UpdatedAt = now,
        };
        ApplyAudit(order, actor, isCreate: true);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            order.Folio = ServiceOrderFolio.Build(catalog.ReadingMode, now);

            try
            {
                await _orders.InsertAsync(order, cancellationToken);
                return order;
            }
            catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
            {
                now = now.AddSeconds(1);
            }
        }

        throw new InvalidOperationException("No se pudo generar un folio unico para la orden de servicio");
    }

    public async Task<ServiceOrderDocument> UpdateAsync(
        string id,
        UpdateServiceOrderInput input,
        AuthActor? actor = null,
        CancellationToken cancellationToken = default)
    {
        RoleAuthorization.EnsureSupervisor(actor);

        if (!ObjectId.TryParse(id, out _))
        {
            throw new InvalidOperationException("El id no es valido");
        }

        var order = await _orders.FindByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("Orden de servicio no encontrada");

        if (order.Status == ServiceOrderStatuses.Blocked
            && await HasPendingChangeRequestAsync(id, cancellationToken))
        {
            throw new InvalidOperationException(
                "La orden tiene una solicitud pendiente; debe resolverse desde solicitudes de cambio");
        }

        if (input.Quantity is int nextQuantity)
        {
            if (nextQuantity <= 0)
            {
                throw new InvalidOperationException("La cantidad debe ser mayor a cero");
            }

            if (nextQuantity != order.Quantity)
            {
                await AssertQuantityCanBeUpdatedAsync(id, nextQuantity, cancellationToken);
                order.Quantity = nextQuantity;
            }
        }

        if (input.Notes is not null)
        {
            order.Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();
        }

        if (!string.IsNullOrWhiteSpace(input.Status))
        {
            var status = input.Status.Trim().ToLowerInvariant();
            if (status is not (
                ServiceOrderStatuses.Open
                or ServiceOrderStatuses.Paused
                or ServiceOrderStatuses.Closed))
            {
                throw new InvalidOperationException("El status solo permite open, paused o closed");
            }

            EnsureStatusTransition(order.Status, status);
            order.Status = status;
        }

        ApplyAudit(order, actor, isCreate: false);
        await _orders.ReplaceAsync(order, cancellationToken);
        return order;
    }

    public Task<ServiceOrderDocument> PauseAsync(
        string id,
        AuthActor? actor = null,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(
            id,
            new UpdateServiceOrderInput(null, null, ServiceOrderStatuses.Paused),
            actor,
            cancellationToken);

    public Task<ServiceOrderDocument> ResumeAsync(
        string id,
        AuthActor? actor = null,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(
            id,
            new UpdateServiceOrderInput(null, null, ServiceOrderStatuses.Open),
            actor,
            cancellationToken);

    public Task<ServiceOrderDocument> CancelAsync(
        string id,
        AuthActor? actor = null,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(
            id,
            new UpdateServiceOrderInput(null, null, ServiceOrderStatuses.Closed),
            actor,
            cancellationToken);

    private static void EnsureStatusTransition(string currentStatus, string nextStatus)
    {
        if (string.Equals(currentStatus, nextStatus, StringComparison.Ordinal))
        {
            return;
        }

        if (string.Equals(currentStatus, ServiceOrderStatuses.Closed, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("La orden cerrada no puede cambiar de status");
        }

        if (string.Equals(currentStatus, ServiceOrderStatuses.Blocked, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "La orden bloqueada debe resolverse desde solicitudes de cambio antes de pausar o cerrar");
        }

        var allowed = (currentStatus, nextStatus) switch
        {
            (ServiceOrderStatuses.Open, ServiceOrderStatuses.Paused) => true,
            (ServiceOrderStatuses.Open, ServiceOrderStatuses.Closed) => true,
            (ServiceOrderStatuses.Paused, ServiceOrderStatuses.Open) => true,
            (ServiceOrderStatuses.Paused, ServiceOrderStatuses.Closed) => true,
            _ => false,
        };

        if (!allowed)
        {
            throw new InvalidOperationException(
                $"No se puede cambiar la orden de {currentStatus} a {nextStatus}");
        }
    }

    public async Task CloseIfVerificationCompletedAsync(
        string serviceOrderId,
        CancellationToken cancellationToken = default)
    {
        var order = await _orders.FindByIdAsync(serviceOrderId, cancellationToken)
            ?? throw new InvalidOperationException("La orden de servicio asociada no existe");

        var progress = await _programming.GetProgressAsync(order.Id, order.Quantity, cancellationToken);
        if (progress.VerifiedCount >= order.Quantity && order.Status != ServiceOrderStatuses.Closed)
        {
            order.Status = ServiceOrderStatuses.Closed;
            await _orders.ReplaceAsync(order, cancellationToken);
        }
    }

    public async Task AssertQuantityCanBeUpdatedAsync(
        string serviceOrderId,
        int quantity,
        CancellationToken cancellationToken = default)
    {
        var order = await _orders.FindByIdAsync(serviceOrderId, cancellationToken)
            ?? throw new InvalidOperationException("Orden de servicio no encontrada");

        var progress = await _programming.GetProgressAsync(serviceOrderId, order.Quantity, cancellationToken);
        if (quantity < progress.ReservedCount
            || quantity < progress.ProgrammedCount
            || quantity < progress.VerifiedCount)
        {
            throw new InvalidOperationException(QuantityBelowProgressMessage);
        }
    }

    public async Task<ResolvedServiceOrderCatalog> ValidateCatalogReferencesAsync(
        string readingMode,
        string? partNumber,
        string? gtin,
        string? rfidProgram,
        CancellationToken cancellationToken = default)
    {
        var mode = readingMode.Trim().ToLowerInvariant();

        if (mode == ServiceOrderReadingModes.Manual)
        {
            var normalizedPart = partNumber?.Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(normalizedPart))
            {
                throw new InvalidOperationException("El numero de parte es obligatorio para una orden manual");
            }

            var partConfig = await _partConfigs.FindActiveByPartNumberAndModeAsync(
                normalizedPart,
                ServiceOrderReadingModes.Manual,
                cancellationToken)
                ?? throw new InvalidOperationException(
                    "El numero de parte no existe o no esta activo para lectura manual");

            return new ResolvedServiceOrderCatalog(
                ServiceOrderReadingModes.Manual,
                normalizedPart,
                null,
                partConfig.RfidProgram);
        }

        if (mode == ServiceOrderReadingModes.SingleScan)
        {
            var normalizedPart = partNumber?.Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(normalizedPart))
            {
                throw new InvalidOperationException("El numero de parte es obligatorio para una orden single scan");
            }

            var partConfig = await _partConfigs.FindActiveByPartNumberAndModeAsync(
                normalizedPart,
                ServiceOrderReadingModes.SingleScan,
                cancellationToken)
                ?? throw new InvalidOperationException(
                    "El numero de parte no existe o no esta activo para lectura single scan");

            if (string.IsNullOrWhiteSpace(partConfig.ExpectedGtin))
            {
                throw new InvalidOperationException(
                    "El numero de parte single scan no tiene GTIN esperado configurado");
            }

            return new ResolvedServiceOrderCatalog(
                ServiceOrderReadingModes.SingleScan,
                normalizedPart,
                partConfig.ExpectedGtin,
                partConfig.RfidProgram);
        }

        if (mode != ServiceOrderReadingModes.DoubleScan)
        {
            throw new InvalidOperationException("El modo de lectura no es valido");
        }

        {
        var normalizedGtin = gtin?.Trim();
        var normalizedProgram = rfidProgram?.Trim().ToUpperInvariant();
        var normalizedPart = partNumber?.Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(normalizedGtin))
        {
            throw new InvalidOperationException("El GTIN es obligatorio para una orden de doble codigo");
        }

        if (string.IsNullOrWhiteSpace(normalizedProgram))
        {
            throw new InvalidOperationException("El RFID program es obligatorio para una orden de doble codigo");
        }

        if (string.IsNullOrWhiteSpace(normalizedPart))
        {
            throw new InvalidOperationException("El numero de parte es obligatorio para una orden de doble lectura");
        }

        if (await _catalog.FindActiveGtinAsync(normalizedGtin, cancellationToken) is null)
        {
            throw new InvalidOperationException("El GTIN seleccionado no existe o no esta activo");
        }

        if (await _catalog.FindActiveRfidProgramAsync(normalizedProgram, cancellationToken) is null)
        {
            throw new InvalidOperationException("El RFID program seleccionado no existe o no esta activo");
        }

        var partConfig = await _partConfigs.FindActiveByPartNumberAndModeAsync(
            normalizedPart,
            ServiceOrderReadingModes.DoubleScan,
            cancellationToken)
            ?? throw new InvalidOperationException(
                "El numero de parte no existe o no esta activo para doble lectura");

        if (string.IsNullOrWhiteSpace(partConfig.ExpectedGtin))
        {
            throw new InvalidOperationException(
                "El numero de parte de doble lectura no tiene GTIN esperado configurado");
        }

        if (!string.Equals(partConfig.ExpectedGtin, normalizedGtin, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "El numero de parte seleccionado no corresponde al GTIN de la orden");
        }

        if (!string.IsNullOrWhiteSpace(partConfig.RfidProgram)
            && !string.Equals(partConfig.RfidProgram, normalizedProgram, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "El numero de parte seleccionado no corresponde al RFID program de la orden");
        }

        return new ResolvedServiceOrderCatalog(
            ServiceOrderReadingModes.DoubleScan,
            normalizedPart,
            normalizedGtin,
            normalizedProgram);
        }
    }

    public Task<bool> HasPendingChangeRequestAsync(
        string serviceOrderId,
        CancellationToken cancellationToken = default) =>
        _context.ServiceOrderChangeRequests
            .Find(request =>
                request.ServiceOrderId == serviceOrderId &&
                request.Status == ServiceOrderChangeRequestStatuses.Pending)
            .AnyAsync(cancellationToken);

    private async Task<List<ServiceOrderWithProgress>> MapWithProgressAsync(
        Task<List<ServiceOrderDocument>> ordersTask,
        CancellationToken cancellationToken)
    {
        var orders = await ordersTask;
        var result = new List<ServiceOrderWithProgress>();

        foreach (var order in orders)
        {
            var progress = await _programming.GetProgressAsync(order.Id, order.Quantity, cancellationToken);
            result.Add(new ServiceOrderWithProgress(order, progress));
        }

        return result;
    }

    private static void ApplyAudit(ServiceOrderDocument order, AuthActor? actor, bool isCreate)
    {
        if (actor is null)
        {
            return;
        }

        order.UpdatedByUserId = actor.UserId;
        order.UpdatedByUsername = actor.Username;

        if (isCreate)
        {
            order.CreatedByUserId = actor.UserId;
            order.CreatedByUsername = actor.Username;
        }
    }

    private static string? NormalizeOptionalCaptureField(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }
}
