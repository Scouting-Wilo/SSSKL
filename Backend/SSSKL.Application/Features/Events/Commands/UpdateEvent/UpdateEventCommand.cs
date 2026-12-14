using Mediator;
using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Application.Features.Events.Commands.UpdateEvent;

/// <summary>Only an organiser or an admin may update the event.</summary>
public sealed record UpdateEventCommand(Guid Id, EventCreateDto Event, string UserId, bool IsAdmin) : IRequest;
