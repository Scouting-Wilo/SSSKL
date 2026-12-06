using CommunityToolkit.Mvvm.ComponentModel;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>One push switch on the settings page. Flipping it calls back to <see cref="SettingsViewModel"/>.</summary>
public sealed partial class NotificationToggleViewModel(string type, bool pushEnabled, Func<NotificationToggleViewModel, bool, Task> changed)
    : ObservableObject
{
    private bool _suppress;

    public string Type { get; } = type;
    public string Title { get; } = NotificationTypeTexts.Title(type);
    public string Description { get; } = NotificationTypeTexts.Description(type);

    [ObservableProperty]
    public partial bool IsEnabled { get; set; } = pushEnabled;

    [ObservableProperty]
    public partial bool IsSaving { get; set; }

    /// <summary>Sets the switch without saving (after a failed save, or a reload).</summary>
    public void Reset(bool pushEnabled)
    {
        _suppress = true;
        try
        {
            IsEnabled = pushEnabled;
        }
        finally
        {
            _suppress = false;
        }
    }

    partial void OnIsEnabledChanged(bool value)
    {
        if (!_suppress)
        {
            _ = changed(this, value);
        }
    }
}
