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
        "Hay mas de una orden abierta; trabaja la mas antigua con material disponible.";

    private readonly ServiceOrderRepository _orders;
    private readonly ServiceOrderProgrammingService _programming;

    public ActiveServiceOrderService(MongoDbContext context)
    {
        _orders = new ServiceOrderRepository(context);
        _programming = new ServiceOrderProgrammingService(context);
    }

    public Task<ActiveServiceOrderResolution?> TryResolveForProgrammingAsync(
        CancellationToken cancellationToken = default) =>
        TryResolveAsync(static progress => progress.RemainingToProgram > 0, cancellationToken);

    public Task<ActiveServiceOrderResolution?> TryResolveForVerificationAsync(
        CancellationToken cancellationToken = default) =>
        TryResolveAsync(static progress => progress.RemainingToVerify > 0, cancellationToken);

    public Task<ActiveServiceOrderResolution?> TryResolveAsync(
        CancellationToken cancellationToken = default) =>
        TryResolveForProgrammingAsync(cancellationToken);

    public async Task<ServiceOrderWithProgress> RequireAsync(
        CancellationToken cancellationToken = default)
    {
        var resolution = await TryResolveForProgrammingAsync(cancellationToken)
            ?? throw new InvalidOperationException(NoActiveOrderMessage);

        return resolution.Active;
    }

    private async Task<ActiveServiceOrderResolution?> TryResolveAsync(
        Func<ServiceOrderProgress, bool> hasRemainingWork,
        CancellationToken cancellationToken)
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

        ServiceOrderWithProgress? active = null;
        var eligibleOpenOrders = new List<ServiceOrderDocument>();

        foreach (var order in ordered)
        {
            var progress = await _programming.GetProgressAsync(order.Id, order.Quantity, cancellationToken);
            if (!hasRemainingWork(progress))
            {
                continue;
            }

            eligibleOpenOrders.Add(order);
            active ??= new ServiceOrderWithProgress(order, progress);
        }

        if (active is null)
        {
            return null;
        }

        return new ActiveServiceOrderResolution(active, eligibleOpenOrders);
    }
}
