namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>The onboarding checklist for new members: which steps they took, and whether they closed it.</summary>
public class OnboardingDto
{
    /// <summary>At least one passkey.</summary>
    public bool HasPasskey { get; set; }

    /// <summary>Push notifications on: a browser subscription or the app registered on a device.</summary>
    public bool HasPush { get; set; }

    public bool HasProfilePicture { get; set; }

    /// <summary>The personal calendar feed was opened at least once (it is created on first use).</summary>
    public bool HasCalendarFeed { get; set; }

    /// <summary>The member closed the checklist; it no longer shows, on any device.</summary>
    public bool Dismissed { get; set; }

    /// <summary>Every step is done.</summary>
    public bool Completed => HasPasskey && HasPush && HasProfilePicture && HasCalendarFeed;
}
