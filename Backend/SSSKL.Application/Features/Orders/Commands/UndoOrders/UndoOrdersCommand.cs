using Mediator;

namespace SSSKL.Application.Features.Orders.Commands.UndoOrders;

/// <summary>
/// Undoes orders that were just placed: the saldo is refunded and tracked stock restored. Allowed for your own orders
/// while you could delete them yourself, for orders you placed for others within <see cref="OrderUndo.Window"/>, and for admins.
/// </summary>
/// <param name="NotifyOthers">Tell the other people on the orders; false for kiosks, which don't notify when ordering either.</param>
public sealed record UndoOrdersCommand(IList<Guid> OrderIds, string UserId, bool IsAdmin, bool NotifyOthers = true) : IRequest;
