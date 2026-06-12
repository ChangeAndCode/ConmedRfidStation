using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;

namespace ConMedRfid.Infrastructure.Services;

public sealed record ActiveServiceOrderResolution(
    ServiceOrderWithProgress Active,
    IReadOnlyList<ServiceOrderDocument> OpenOrders);

public sealed class ActiveServiceOrderService
{
    public const string NoActiveOrderMessage =
        "No hay una orden de servicio activa en planta. El supervisor debe crear una orden abierta.";

    public const string MultipleOpenOrdersMessage =
        "Hay mas de una orden abierta; trabaja la mas antigua hasta completarla.";

    private readonly ServiceOrderRepository _orders;
    private readonly ServiceOrderProgrammingService _programming;

    public ActiveServiceOrderService(MongoDbContext context)
    {
        _orders = new ServiceOrderRepository(context);
        _programming = new ServiceOrderProgrammingService(context);
    }

    public async Task<ActiveServiceOrderResolution?> TryResolveAsync(
        CancellationToken cancellationToken = default)
    {
        var openOrders = await _orders.ListOpenAsync(cancellationToken);
        if (openOrders.Count == 0)
        {
            return null;
        }

        var ordered = openOrders
            .OrderBy(order => order.CreatedAt)
            .ThenBy(order => order.Folio, StringComparer.Ordinal)
            .ToList();

        var active = ordered[0];
        var progress = await _programming.GetProgressAsync(active.Id, active.Quantity, cancellationToken);

        return new ActiveServiceOrderResolution(
            new ServiceOrderWithProgress(active, progress),
            ordered);
    }

    public async Task<ServiceOrderWithProgress> RequireAsync(
        CancellationToken cancellationToken = default)
    {
        var resolution = await TryResolveAsync(cancellationToken)
            ?? throw new InvalidOperationException(NoActiveOrderMessage);

        return resolution.Active;
    }
}
