using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IApplicationUserRepository
{
    Task<int> GetCount();
    Task<int> GetCountAll();
    public Task<IList<ApplicationUser>> GetAll();
    // Paged overload - return only the requested users (Skip/Take)
    public Task<IList<ApplicationUser>> GetAllPaged(int skip, int take);
    public Task<IList<ApplicationUser>> GetAllForAdminPaged(int skip, int take);
    // Batch lookup of display fields for a known set of user ids (leaderboard rendering)
    public Task<IList<ApplicationUser>> GetByIds(IEnumerable<string> ids);
    // Ids of the most recently active consumer users, ordered by LastOrdered desc
    public Task<IList<string>> GetTopActiveUserIds(int take);
    public Task<ApplicationUser> GetById(string id);
    public Task<ApplicationUser?> FindById(string id);
    public Task<IList<string>> GetAllIds();
    /// <summary>The ids of the users that have a profile picture.</summary>
    public Task<IList<string>> GetIdsWithProfilePicture();
    public Task<ApplicationUser> GetByUsername(string username);
    public Task<IList<ApplicationUser>> GetAllForAdmin();
    /// <summary>Ids of members who order (not kiosk, guest, reviewer or archived accounts).</summary>
    public Task<IList<string>> GetConsumerIds();
    /// <summary>Members (not archived, pending, kiosk or review accounts) with this birthday, by name.</summary>
    public Task<IList<ApplicationUser>> GetWithBirthday(IReadOnlyCollection<(int Month, int Day)> days);
    /// <summary>Every member with a birthday, for the calendar feed.</summary>
    public Task<IList<ApplicationUser>> GetAllWithBirthday();
    /// <summary>Sets or clears (both null) the member's birthday.</summary>
    public Task SetBirthday(string userId, int? month, int? day);
    /// <summary>Users with a saldo below <paramref name="threshold"/> whose last low-saldo push is older than <paramref name="notifiedBefore"/> (or never sent).</summary>
    public Task<IList<string>> GetIdsWithSaldoBelowNotNotifiedSince(decimal threshold, DateTime notifiedBefore);
    public Task SetLowBalanceNotifiedOn(IEnumerable<string> userIds, DateTime notifiedOn);
    /// <summary>The user whose calendar feed has this token, or null.</summary>
    public Task<ApplicationUser?> FindByCalendarFeedToken(string token);
    /// <summary>Stores a new calendar feed token for the user; the old feed URL stops working.</summary>
    public Task SetCalendarFeedToken(string userId, string token);
    /// <summary>
    /// Active members (the users overview's people) whose name, surname or user name contains
    /// <paramref name="term"/>, case-insensitive, by name.
    /// </summary>
    public Task<IList<ApplicationUser>> Search(string term, int take);
    /// <summary>
    /// Archives the account in one transaction: anonymises the personal data (name "Oud-lid", no email, phone or
    /// description, user name <paramref name="anonymousUserName"/>), removes the password, passkeys, 2FA data,
    /// logins, roles, push subscriptions, device tokens, notifications and calendar feed token, changes the
    /// security stamp (so tokens and cookies stop working) and locks the account out for good. Orders, top-ups,
    /// order corrections, the saldo and the stats stay.
    /// </summary>
    public Task Archive(string userId, string anonymousUserName, DateTime archivedOn);
    /// <summary>
    /// Accounts created before <paramref name="createdBefore"/> (UTC) whose email address was never confirmed and that
    /// have no history: no saldo, orders, top-ups, order corrections, quotes or events. Safe to delete.
    /// </summary>
    public Task<IList<string>> GetUnconfirmedIdsWithoutHistory(DateTime createdBefore);
    /// <summary>
    /// Whether the user has anything that must outlive the account: a saldo, orders, top-ups, transfers, order
    /// corrections, quotes or events. Without it the account can be deleted instead of archived.
    /// </summary>
    public Task<bool> HasHistory(string userId);
    /// <summary>Records that the user closed the onboarding checklist.</summary>
    public Task SetOnboardingDismissed(string userId, DateTime dismissedOn);
    /// <summary>Records that the user saw the "Ontdek SSSKL" page.</summary>
    public Task SetFeatureTourSeen(string userId, DateTime seenOn);
}