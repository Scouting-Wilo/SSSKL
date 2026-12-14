using Mediator;

namespace SSSKL.Application.Features.Orders.Commands.ResolveOrderCorrection;

/// <summary>An admin approves (the order is deleted and refunded) or rejects a correction request.</summary>
public sealed record ResolveOrderCorrectionCommand(Guid CorrectionId, string AdminId, bool Approve, string? Note) : IRequest;
