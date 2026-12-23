using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Events;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Contracts.Telemetry;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Events;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Orders.Commands.CreateOrder;

internal sealed class CreateOrderHandler(
    IOrderRepository orderRepository,
    IProductRepository productRepository,
    IApplicationUserRepository applicationUserRepository,
    IPurchaseNotifier purchaseNotifier,
    IUserNotifier userNotifier,
    IDomainEventDispatcher eventDispatcher,
    IPushWarnings pushWarnings,
    IGlobalSettingRepository settings,
    ILogger<CreateOrderHandler> logger) : IRequestHandler<CreateOrderCommand, OrderPlacedDto>
{
    public async ValueTask<OrderPlacedDto> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        var order = request.Order ?? throw new ArgumentNullException(nameof(request), "Order is required");

        // A retry of a request that was already placed returns the first answer instead of charging again.
        var requestKey = BuildRequestKey(request);
        if (requestKey != null && await FindEarlierResult(requestKey) is { } earlier)
            return earlier;

        // Batch-fetch products and users instead of one query per id
        var products = await productRepository.GetByIds(order.Products);
        if (products.Count != order.Products.Count)
            throw new NotFoundException("Product not found");

        var userIds = order.Users.Select(u => u.ToString()).ToList();
        var users = await applicationUserRepository.GetByIds(userIds);
        if (users.Count != userIds.Count)
            throw new NotFoundException("ApplicationUser not found");

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Create order for {ProductsCount} products and {UsersCount} users", products.Count, users.Count);

        var orders = products
            .SelectMany(p => GenerateUserOrders(users, p, order.AmountFor(p.Id), order.Split))
            .ToList();
        var placedById = request.PlacedById ?? request.ActingUserId;
        foreach (var o in orders) o.PlacedById = placedById;

        var minimumSaldo = await OrderSettings.GetMinimumSaldo(settings);
        if (minimumSaldo is { } minimum)
            EnsureAboveMinimum(users, orders, minimum);

        var placed = new OrderPlacedDto
        {
            OrderIds = orders.Select(o => o.Id).ToList(),
            UndoUntil = orders.Select(o => o.CreatedOn).DefaultIfEmpty(DateTime.UtcNow).Min() + OrderUndo.Window
        };
        if (requestKey != null) requestKey.Result = JsonSerializer.Serialize(placed);

        // CreateRange updates the loaded users and products in memory; keep the values before for the warnings.
        var saldoBefore = users.ToDictionary(u => u.Id, u => u.Saldo);
        var stockBefore = products.ToDictionary(p => p.Id, p => p.Stock);

        var created = await orderRepository.CreateRange(orders, new OrderCreateOptions(minimumSaldo, requestKey));
        if (!created && requestKey != null)
        {
            // A concurrent retry with the same key won the race; answer with what it placed.
            return await FindEarlierResult(requestKey)
                   ?? throw new ConflictException("Deze bestelling wordt al verwerkt.");
        }
        SssklTelemetry.RecordOrders(orders);

        // The orders are committed at this point. Everything below is best effort: a failure in
        // live updates, achievements or notifications must not report the order as failed,
        // because the kiosk would then retry and charge the users twice.
        await RunSideEffect("live purchase broadcast", () => NotifyPurchase(orders));

        foreach (var o in orders)
        {
            await eventDispatcher.DispatchAsync(new OrderPlacedEvent(o));
        }

        // Notify users if someone ordered on their behalf
        if (!string.IsNullOrEmpty(request.ActingUserId))
        {
            await RunSideEffect("on-behalf notifications", () => NotifyOnBehalf(request.ActingUserId, users, products));
        }

        await RunSideEffect("low saldo warnings", () => pushWarnings.CheckBalancesAsync(
            users.Select(u => new BalanceChange(u.Id, saldoBefore[u.Id], u.Saldo))));
        await RunSideEffect("low stock warnings", () => pushWarnings.CheckStockAsync(
            products.Select(p => new StockChange(p, stockBefore[p.Id]))));

        return placed;
    }

    /// <summary>
    /// One order per user. When the order is split, everyone pays their share of the price, and the items are
    /// divided so that the amounts add up to what was ordered: 1 split over 2 people is 1 + 0, 3 over 2 is 2 + 1.
    /// </summary>
    internal static List<Order> GenerateUserOrders(IList<ApplicationUser> userList, Product p, int amount, bool goingDutch)
    {
        var paid = goingDutch ? decimal.Round(p.Price / userList.Count, 2, MidpointRounding.ToPositiveInfinity) : p.Price;

        return userList.Select((u, index) => new Order
        {
            User = u,
            Amount = goingDutch ? amount / userList.Count + (index < amount % userList.Count ? 1 : 0) : amount,
            Paid = paid * amount,
            ProductNaam = p.Name,
            Product = p
        }).ToList();
    }

    /// <summary>Refuses the order with a 409 when it would take someone's saldo below the minimum.</summary>
    private static void EnsureAboveMinimum(IList<ApplicationUser> users, IList<Order> orders, decimal minimum)
    {
        var below = users
            .Where(u => u.Saldo - orders.Where(o => o.User.Id == u.Id).Sum(o => o.Paid) < minimum)
            .Select(u => u.FullName)
            .ToList();
        if (below.Count == 0) return;

        var names = string.Join(", ", below);
        throw new ConflictException(
            $"Onvoldoende saldo: {names} {(below.Count == 1 ? "zou" : "zouden")} onder het minimum van " +
            $"{minimum.ToString("C", CultureInfo.GetCultureInfo("nl-NL"))} komen. Waardeer eerst op: op Mijn saldo staat hoe.",
            ConflictException.MinimumSaldo);
    }

    private static OrderRequestKey? BuildRequestKey(CreateOrderCommand request)
    {
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey)) return null;

        var order = request.Order;
        var parts = new List<string>
        {
            string.Join(',', order.Products.Order()),
            string.Join(',', order.Users.Order()),
            order.Amount.ToString(CultureInfo.InvariantCulture),
            order.Split ? "split" : "full"
        };
        // Only when set, so keys stored before per-product amounts existed still match.
        if (order.ProductAmounts is { Count: > 0 } amounts)
        {
            parts.Add(string.Join(',', amounts.OrderBy(a => a.Key)
                .Select(a => $"{a.Key}={a.Value.ToString(CultureInfo.InvariantCulture)}")));
        }
        var fingerprint = string.Join('|', parts);
        return new OrderRequestKey
        {
            Key = $"{request.PlacedById ?? request.ActingUserId}:{request.IdempotencyKey.Trim()}",
            RequestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint)))
        };
    }

    private async Task<OrderPlacedDto?> FindEarlierResult(OrderRequestKey key)
    {
        var stored = await orderRepository.GetRequestKey(key.Key);
        if (stored == null) return null;
        if (!string.Equals(stored.RequestHash, key.RequestHash, StringComparison.Ordinal))
            throw new ConflictException("Deze Idempotency-Key is al gebruikt voor een andere bestelling.");

        logger.LogInformation("Order request repeated with the same idempotency key; returning the first result");
        return JsonSerializer.Deserialize<OrderPlacedDto>(stored.Result);
    }

    private async Task RunSideEffect(string name, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            SssklTelemetry.RecordSideEffectFailure(name);
            logger.LogError(ex, "{SideEffect} failed after order was saved", name);
        }
    }

    private async Task NotifyPurchase(IEnumerable<Order> orders)
    {
        var date = DateTime.Now;
        foreach (var order in orders)
        {
            await purchaseNotifier.NotifyUserPurchaseAsync(new UserPurchaseEvent(
                order.User.FullName,
                order.ProductNaam,
                order.Amount,
                date
            ));
        }
    }

    private async Task NotifyOnBehalf(string actingUserId, IList<ApplicationUser> users, IList<Product> products)
    {
        var actingUser = await applicationUserRepository.GetById(actingUserId);
        var actingUserName = actingUser?.FullName ?? "Iemand";
        var productNames = string.Join(", ", products.Select(p => p.Name));

        foreach (var u in users.Where(u => u.Id != actingUserId))
        {
            await userNotifier.NotifyAsync(
                u.Id,
                "Nieuwe bestelling!",
                $"{actingUserName} heeft {productNames} voor je besteld!",
                "/orders/personal",
                sendPush: true,
                type: NotificationType.Orders);
        }
    }
}
