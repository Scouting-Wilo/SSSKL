using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

public enum OnboardingStepKind
{
    Passkey,
    Push,
    Picture,
    Calendar
}

/// <summary>One step of the onboarding checklist on the Profiel tab.</summary>
public sealed record OnboardingStepItem(OnboardingStepKind Kind, string Title, string Description, string Icon, bool IsDone)
{
    public bool IsNotDone => !IsDone;

    /// <summary>For screen readers: the title, and "Gedaan" once done.</summary>
    public string Semantics => IsDone ? $"{Title}, {Texts.OnboardingDone}" : Title;
}

/// <summary>
/// The onboarding checklist for new members, like the SPA's card: passkey, push, profile picture and calendar feed.
/// In the app, push counts as on when this device's token is registered (<c>PushRegistration</c>), not when some
/// other device or browser gets pushes.
/// </summary>
public static class OnboardingChecklist
{
    /// <summary>Members only: not kiosk accounts or guests.</summary>
    public static bool IsFor(CurrentUser user) =>
        user.Roles.Contains(RoleNames.User) && !user.Roles.Contains(RoleNames.Kiosk);

    /// <summary>The steps to show, in order, each with whether it is done.</summary>
    /// <param name="state">The member's onboarding state from the API.</param>
    /// <param name="pushAvailable">This build can get a push token; without it the push step can't be done, so it is left out.</param>
    /// <param name="pushRegistered">This device's token is registered.</param>
    public static IReadOnlyList<OnboardingStepItem> Build(OnboardingState state, bool pushAvailable, bool pushRegistered)
    {
        var steps = new List<OnboardingStepItem>
        {
            new(OnboardingStepKind.Passkey, Texts.OnboardingPasskey, Texts.OnboardingPasskeyDescription, Icons.Lock, state.HasPasskey)
        };
        if (pushAvailable)
        {
            steps.Add(new(OnboardingStepKind.Push, Texts.OnboardingPush, Texts.OnboardingPushDescription, Icons.Bell, pushRegistered));
        }
        steps.Add(new(OnboardingStepKind.Picture, Texts.OnboardingPicture, Texts.OnboardingPictureDescription, Icons.Photo, state.HasProfilePicture));
        steps.Add(new(OnboardingStepKind.Calendar, Texts.OnboardingCalendar, Texts.OnboardingCalendarDescription, Icons.CalendarPlus, state.HasCalendarFeed));
        return steps;
    }

    /// <summary>Shown while the member hasn't closed it and not every step is done.</summary>
    public static bool ShouldShow(OnboardingState state, IReadOnlyList<OnboardingStepItem> steps) =>
        !state.Dismissed && steps.Any(s => !s.IsDone);
}
