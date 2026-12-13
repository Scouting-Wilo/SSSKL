using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.EventPolls;

/// <summary>Lookups and rules shared by the date poll handlers.</summary>
internal static class EventPollAccess
{
    public const string NotFoundMessage = "Poll not found";

    public static async Task<EventPoll> GetExisting(this IEventPollRepository repository, Guid id) =>
        await repository.GetById(id) ?? throw new NotFoundException(NotFoundMessage);

    /// <summary>Whether the user may see and answer the poll: admins always, others when it has no roles or they have one of them.</summary>
    public static bool CanSee(EventPoll poll, IList<string> userRoles) =>
        userRoles.Contains(Roles.Admin) ||
        poll.RequiredRoles.Count == 0 ||
        poll.RequiredRoles.Any(r => r.Name != null && userRoles.Contains(r.Name));

    /// <summary>Gets the poll the user may see; a poll they may not see is reported as not found.</summary>
    public static async Task<(EventPoll Poll, bool IsAdmin)> GetVisible(
        IEventPollRepository repository, IUserRoleProvider roleProvider, Guid id, string userId)
    {
        var poll = await repository.GetExisting(id);
        var roles = await roleProvider.GetRoles(userId);
        if (!CanSee(poll, roles))
            throw new NotFoundException(NotFoundMessage);
        return (poll, roles.Contains(Roles.Admin));
    }

    public static bool CanManage(EventPoll poll, string userId, bool isAdmin) => poll.CreatorId == userId || isAdmin;

    /// <summary>Editing, closing and deleting: the creator or an admin.</summary>
    public static void EnsureCanManage(EventPoll poll, string userId, bool isAdmin, string action)
    {
        if (!CanManage(poll, userId, isAdmin))
            throw new UnauthorizedAccessException($"Only the creator or an admin can {action} this poll.");
    }

    public static async Task<(IList<string> Roles, bool IsAdmin)> GetUserAccess(IUserRoleProvider roleProvider, string userId)
    {
        var roles = await roleProvider.GetRoles(userId);
        return (roles, roles.Contains(Roles.Admin));
    }

    public static void ApplyDetails(EventPoll poll, EventPollCreateDto dto)
    {
        poll.Title = dto.Title.Trim();
        poll.Description = dto.Description?.Trim() ?? string.Empty;
        poll.Deadline = dto.Deadline.HasValue ? ToUtc(dto.Deadline.Value) : null;
    }

    /// <summary>
    /// Sets the options from <paramref name="options"/>: ones with the id of an existing option keep it (and its answers),
    /// others are new. An id that isn't one of the poll's options is rejected.
    /// </summary>
    public static void ApplyOptions(EventPoll poll, IEnumerable<EventPollOptionCreateDto> options)
    {
        var existing = poll.Options.ToDictionary(o => o.Id);
        var result = new List<EventPollOption>();
        foreach (var dto in options)
        {
            EventPollOption option;
            if (dto.Id is { } id)
            {
                if (!existing.TryGetValue(id, out var current) || result.Contains(current))
                    throw new ArgumentException("Onbekende datumoptie.");
                option = current;
            }
            else
            {
                option = new EventPollOption { PollId = poll.Id };
            }
            option.StartDateTime = ToUtc(dto.StartDateTime);
            option.EndDateTime = dto.EndDateTime.HasValue ? ToUtc(dto.EndDateTime.Value) : null;
            result.Add(option);
        }
        poll.Options = result;
    }

    public static async Task ApplyRequiredRoles(IRoleRepository roleRepository, EventPoll poll, IEnumerable<string>? requiredRoles)
    {
        poll.RequiredRoles.Clear();
        var names = requiredRoles?.Where(n => !string.IsNullOrWhiteSpace(n))
            .Except(Roles.AllProtected, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (names == null || names.Count == 0)
            return;

        foreach (var role in await roleRepository.GetByNames(names))
        {
            poll.RequiredRoles.Add(role);
        }
    }

    /// <summary>Everyone who may answer: the members (no roles), or the members of the poll's roles.</summary>
    public static async Task<IList<string>> GetInvitedUserIds(
        EventPoll poll, IApplicationUserRepository userRepository, IRoleRepository roleRepository)
    {
        var ids = poll.RequiredRoles.Count == 0
            ? await userRepository.GetConsumerIds()
            : await roleRepository.GetUserIdsInRoles(poll.RequiredRoles.Select(r => r.Name!).Where(n => n != null));
        return ids.Distinct(StringComparer.Ordinal).ToList();
    }

    public static string Link(Guid pollId) => $"/events/polls/{pollId}";

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
