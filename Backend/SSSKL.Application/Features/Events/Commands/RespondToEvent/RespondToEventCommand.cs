using Mediator;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Events.Commands.RespondToEvent;

/// <param name="SetNote">True for the answer endpoint, which sets <paramref name="Note"/> (null clears it); v1's rsvp keeps the note.</param>
public sealed record RespondToEventCommand(Guid Id, string UserId, EventResponseStatus Status, string? Note = null, bool SetNote = false) : IRequest;
