using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class ServiceOrderChangeRequestService
{
    private readonly MongoDbContext _context;
    private readonly ServiceOrderRepository _orders;
    private readonly ServiceOrderManagementService _management;

    public ServiceOrderChangeRequestService(MongoDbContext context)
    {
        _context = context;
        _orders = new ServiceOrderRepository(context);
        _management = new ServiceOrderManagementService(context);
    }

    public async Task<List<ServiceOrderChangeRequestDocument>> ListAsync(
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var filter = string.IsNullOrWhiteSpace(status)
            ? Builders<ServiceOrderChangeRequestDocument>.Filter.Empty
            : Builders<ServiceOrderChangeRequestDocument>.Filter.Eq(
                request => request.Status,
                status.Trim().ToLowerInvariant());

        return await _context.ServiceOrderChangeRequests
            .Find(filter)
            .SortByDescending(request => request.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceOrderChangeRequestDocument> CreateAsync(
        string serviceOrderId,
        string requestType,
        AuthActor? actor = null,
        CancellationToken cancellationToken = default)
    {
        RoleAuthorization.EnsureSupervisor(actor);

        if (!ObjectId.TryParse(serviceOrderId, out _))
        {
            throw new InvalidOperationException("El id no es valido");
        }

        var normalizedType = requestType.Trim().ToLowerInvariant();
        if (normalizedType is not (
            ServiceOrderChangeRequestTypes.MissingProduct or ServiceOrderChangeRequestTypes.ExtraProduct))
        {
            throw new InvalidOperationException("El tipo de solicitud no es valido");
        }

        var order = await _orders.FindByIdAsync(serviceOrderId, cancellationToken)
            ?? throw new InvalidOperationException("Orden de servicio no encontrada");

        if (order.Status != ServiceOrderStatuses.Open)
        {
            throw new InvalidOperationException("La orden de servicio no esta disponible para solicitar cambios");
        }

        if (await _management.HasPendingChangeRequestAsync(serviceOrderId, cancellationToken))
        {
            throw new InvalidOperationException("La orden ya tiene una solicitud de cambio pendiente");
        }

        var now = DateTime.UtcNow;
        var changeRequest = new ServiceOrderChangeRequestDocument
        {
            Id = ObjectId.GenerateNewId().ToString(),
            ServiceOrderId = serviceOrderId,
            ServiceOrderFolio = order.Folio,
            RequestType = normalizedType,
            Status = ServiceOrderChangeRequestStatuses.Pending,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _context.ServiceOrderChangeRequests.InsertOneAsync(changeRequest, cancellationToken: cancellationToken);

        order.Status = ServiceOrderStatuses.Blocked;
        order.UpdatedAt = now;
        await _orders.ReplaceAsync(order, cancellationToken);

        return changeRequest;
    }

    public async Task<(ServiceOrderDocument Order, ServiceOrderChangeRequestDocument ChangeRequest)> ResolveAsync(
        string changeRequestId,
        ResolveChangeRequestInput input,
        AuthActor? actor = null,
        CancellationToken cancellationToken = default)
    {
        RoleAuthorization.EnsureSupervisor(actor);

        if (!ObjectId.TryParse(changeRequestId, out _))
        {
            throw new InvalidOperationException("El id no es valido");
        }

        var changeRequest = await _context.ServiceOrderChangeRequests
            .Find(request => request.Id == changeRequestId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Solicitud de cambio no encontrada");

        if (changeRequest.Status != ServiceOrderChangeRequestStatuses.Pending)
        {
            throw new InvalidOperationException("La solicitud de cambio ya fue resuelta");
        }

        var order = await _orders.FindByIdAsync(changeRequest.ServiceOrderId, cancellationToken)
            ?? throw new InvalidOperationException("La orden de servicio asociada no existe");

        var nextReadingMode = string.IsNullOrWhiteSpace(input.ReadingMode)
            ? order.ReadingMode
            : input.ReadingMode.Trim().ToLowerInvariant();
        var nextPartNumber = input.PartNumber ?? order.PartNumber;
        var nextGtin = input.Gtin ?? order.Gtin;
        var nextRfidProgram = input.RfidProgram ?? order.RfidProgram;
        var nextQuantity = input.Quantity ?? order.Quantity;
        var nextStatus = string.IsNullOrWhiteSpace(input.Status)
            ? ServiceOrderStatuses.Open
            : input.Status.Trim().ToLowerInvariant();

        if (nextStatus is not (ServiceOrderStatuses.Open or ServiceOrderStatuses.Closed))
        {
            throw new InvalidOperationException("El status solo permite open o closed al resolver la solicitud");
        }

        var catalog = await _management.ValidateCatalogReferencesAsync(
            nextReadingMode,
            nextPartNumber,
            nextGtin,
            nextRfidProgram,
            cancellationToken);

        if (nextQuantity != order.Quantity)
        {
            await _management.AssertQuantityCanBeUpdatedAsync(order.Id, nextQuantity, cancellationToken);
        }

        order.ReadingMode = catalog.ReadingMode;
        order.PartNumber = catalog.PartNumber;
        order.Gtin = catalog.Gtin;
        order.RfidProgram = catalog.RfidProgram;
        order.Quantity = nextQuantity;
        order.Status = nextStatus;
        order.Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();

        var now = DateTime.UtcNow;
        order.UpdatedAt = now;
        if (actor is not null)
        {
            order.UpdatedByUserId = actor.UserId;
            order.UpdatedByUsername = actor.Username;
        }

        await _orders.ReplaceAsync(order, cancellationToken);

        changeRequest.Status = ServiceOrderChangeRequestStatuses.Resolved;
        changeRequest.ResolvedAt = now;
        changeRequest.UpdatedAt = now;
        changeRequest.ResolutionNotes = string.IsNullOrWhiteSpace(input.ResolutionNotes)
            ? null
            : input.ResolutionNotes.Trim();

        if (actor is not null)
        {
            changeRequest.ResolvedByUserId = actor.UserId;
            changeRequest.ResolvedByUsername = actor.Username;
        }

        await _context.ServiceOrderChangeRequests.ReplaceOneAsync(
            request => request.Id == changeRequest.Id,
            changeRequest,
            cancellationToken: cancellationToken);

        return (order, changeRequest);
    }
}
