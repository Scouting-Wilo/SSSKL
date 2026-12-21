using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Events.Commands.RespondToEvent;

internal sealed class RespondToEventHandler(IEventRepository eventRepository, IUserRoleProvider roleProvider, TimeProvider timeProvider)
    : IRequestHandler<RespondToEventCommand>
{
    public async ValueTask<Unit> Handle(RespondToEventCommand request, CancellationToken cancellationToken)
    {
        var e = await eventRepository.GetExisting(request.Id);

        if (e.RequiredRoles.Count > 0)
        {
            var userRoles = await roleProvider.GetRoles(request.UserId);
            if (!userRoles.Contains(Roles.Admin) && !e.RequiredRoles.Any(r => userRoles.Contains(r.Name!)))
            {
                throw new UnauthorizedAccessException("You don't have the required role to RSVP to this event.");
            }
        }

        if (e.IsResponseClosed(timeProvider.GetUtcNow().UtcDateTime))
        {
            throw new ConflictException("De aanmelddeadline is verstreken.");
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > EventResponse.MaxNoteLength })
        {
            throw new ArgumentException($"Een opmerking is hooguit {EventResponse.MaxNoteLength} tekens.");
        }

        var response = await eventRepository.GetResponse(request.Id, request.UserId);
        var alreadyAccepted = response?.Status == EventResponseStatus.Accepted;
        if (request.Status == EventResponseStatus.Accepted && !alreadyAccepted && e.IsFull)
        {
            throw new ConflictException("Dit evenement zit vol.");
        }

        if (response == null)
        {
            await eventRepository.AddResponse(new EventResponse
            {
                EventId = request.Id,
                UserId = request.UserId,
                Status = request.Status,
                Note = request.SetNote ? note : null
            });
            return Unit.Value;
        }

        response.Status = request.Status;
        if (request.SetNote)
        {
            response.Note = note;
        }
        await eventRepository.UpdateResponse(response);

        return Unit.Value;
    }
}
