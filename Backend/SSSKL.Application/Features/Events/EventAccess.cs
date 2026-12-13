using Ganss.Xss;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Events;

/// <summary>Lookups and rules shared by the event handlers.</summary>
internal static class EventAccess
{
    public static async Task<Event> GetExisting(this IEventRepository eventRepository, Guid id) =>
        await eventRepository.GetById(id) ?? throw new NotFoundException("Event not found");

    public static async Task<(IList<string>? UserRoles, bool IsAdmin)> GetUserAccess(IUserRoleProvider roleProvider, string? userId)
    {
        if (string.IsNullOrEmpty(userId))
            return (null, false);

        var userRoles = await roleProvider.GetRoles(userId);
        return (userRoles, userRoles.Contains(Roles.Admin));
    }

    /// <summary>
    /// Whether someone with these roles may see the event: events without required roles are open to everyone
    /// (signed out too), the others only to admins and members with one of the roles.
    /// </summary>
    public static bool CanSee(Event e, IList<string>? userRoles, bool isAdmin) =>
        e.RequiredRoles.Count == 0 || isAdmin ||
        (userRoles != null && e.RequiredRoles.Any(r => userRoles.Contains(r.Name!)));

    /// <summary>The event, or <see cref="NotFoundException"/> when it doesn't exist or the user may not see it.</summary>
    public static async Task<Event> GetVisible(this IEventRepository eventRepository, IUserRoleProvider roleProvider, Guid id, string? userId)
    {
        var e = await eventRepository.GetExisting(id);
        if (e.RequiredRoles.Count == 0)
            return e;

        var (userRoles, isAdmin) = await GetUserAccess(roleProvider, userId);
        return CanSee(e, userRoles, isAdmin) ? e : throw new NotFoundException("Event not found");
    }

    /// <summary>Editing (details, image, organisers): any organiser or an admin.</summary>
    public static void EnsureCanManage(Event e, string userId, bool isAdmin, string action)
    {
        if (!e.IsOrganiser(userId) && !isAdmin)
            throw new UnauthorizedAccessException($"Only an organiser or an admin can {action} this event.");
    }

    /// <summary>Deleting: only the creator or an admin, not co-organisers.</summary>
    public static void EnsureCanDelete(Event e, string userId, bool isAdmin)
    {
        if (e.CreatorId != userId && !isAdmin)
            throw new UnauthorizedAccessException("Only the creator or an admin can delete this event.");
    }

    /// <summary>
    /// Sets the co-organisers from <paramref name="organiserIds"/> (the creator is left out: always an organiser).
    /// Null keeps the current ones. Unknown user ids are rejected.
    /// </summary>
    public static async Task ApplyOrganisers(IApplicationUserRepository userRepository, Event e, IEnumerable<string>? organiserIds)
    {
        if (organiserIds == null)
            return;

        var ids = organiserIds
            .Where(id => !string.IsNullOrWhiteSpace(id) && id != e.CreatorId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var known = (await userRepository.GetByIds(ids)).Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
        if (ids.Any(id => !known.Contains(id)))
            throw new ArgumentException("One or more organisers do not exist.");

        e.Organisers = ids.Select(id => new EventOrganiser { EventId = e.Id, UserId = id }).ToList();
    }

    public static void ApplyDetails(Event e, EventCreateDto dto)
    {
        var sanitizer = new HtmlSanitizer();

        e.Title = dto.Title;
        e.Description = sanitizer.Sanitize(dto.Description);
        e.StartDateTime = dto.StartDateTime.GetValueOrDefault();
        e.EndDateTime = dto.EndDateTime.GetValueOrDefault();
        e.LocationName = dto.LocationName;
        e.Latitude = dto.Latitude;
        e.Longitude = dto.Longitude;
        e.ResponseDeadline = dto.ResponseDeadline.HasValue ? ToUtc(dto.ResponseDeadline.Value) : null;
        e.MaxAttendees = dto.MaxAttendees;
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    public static async Task ApplyRequiredRoles(IRoleRepository roleRepository, Event e, IEnumerable<string>? requiredRoles)
    {
        e.RequiredRoles.Clear();
        if (requiredRoles == null || !requiredRoles.Any())
            return;

        var rolesToFetch = requiredRoles.Except(Roles.AllProtected, StringComparer.OrdinalIgnoreCase);
        var newRoles = await roleRepository.GetByNames(rolesToFetch);
        foreach (var role in newRoles)
        {
            e.RequiredRoles.Add(role);
        }
    }
}
