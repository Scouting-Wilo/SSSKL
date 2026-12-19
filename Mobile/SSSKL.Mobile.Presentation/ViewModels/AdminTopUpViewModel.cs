using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A quick amount on the top-up sheet ("€ 20,00").</summary>
public sealed record QuickAmount(decimal Value)
{
    public string Label => Display.Money(Value);
}

/// <summary>
/// The admins' top-up sheet (from Saldolijst or a member's profile): an amount, quick amounts and an optional
/// note for the member's saldo history, booked with <c>POST topup</c>. Replaces the SPA's top-up page in a WebView.
/// </summary>
public sealed partial class AdminTopUpViewModel(
    ISssklApi api,
    IUserDialogs dialogs,
    IHaptics haptics,
    ILogger<AdminTopUpViewModel> logger) : ObservableObject
{
    /// <summary>The most one top-up may be, against typos (an extra zero).</summary>
    public const decimal MaxAmount = 1000m;

    /// <summary>The API's limit for the note.</summary>
    public const int MaxDescriptionLength = 100;

    public IReadOnlyList<QuickAmount> QuickAmounts { get; } = [new(10m), new(20m), new(50m)];

    public TopUpTarget? Target { get; private set; }

    [ObservableProperty]
    public partial string Title { get; set; } = Texts.TopUpSheetTitle;

    [ObservableProperty]
    public partial string CurrentSaldoText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AfterText), nameof(HasAfter))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial string AmountText { get; set; } = "";

    [ObservableProperty]
    public partial string Description { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial bool IsSubmitting { get; set; }

    /// <summary>The saldo after this top-up ("Daarna € 25,00"), while the amount is valid.</summary>
    public string AfterText =>
        Target is not null && SaldoTransferViewModel.ParseAmount(AmountText) is { } amount && amount <= MaxAmount
            ? string.Format(Display.Dutch, Texts.TopUpAfterFormat, Display.Money(Target.Saldo + amount))
            : "";

    public bool HasAfter => AfterText.Length > 0;

    /// <summary>The top-up was booked (true) or the sheet should close without one (false).</summary>
    public event EventHandler<bool>? Completed;

    public void Prepare(TopUpTarget target)
    {
        Target = target;
        Title = string.Format(Display.Dutch, Texts.TopUpForFormat, target.DisplayName);
        CurrentSaldoText = string.Format(Display.Dutch, Texts.TopUpCurrentFormat, Display.Money(target.Saldo));
        AmountText = "";
        Description = "";
    }

    [RelayCommand]
    private void SetAmount(QuickAmount amount)
    {
        haptics.Selection();
        AmountText = amount.Value.ToString("0.##", Display.Dutch);
    }

    private bool CanSubmit() => !IsSubmitting && Target is not null && !string.IsNullOrWhiteSpace(AmountText);

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task SubmitAsync()
    {
        if (Target is not { } target)
        {
            return;
        }
        if (SaldoTransferViewModel.ParseAmount(AmountText) is not { } amount)
        {
            await dialogs.AlertAsync(Texts.Error, Texts.TopUpInvalidAmount);
            return;
        }
        if (amount > MaxAmount)
        {
            await dialogs.AlertAsync(Texts.Error, string.Format(Display.Dutch, Texts.TopUpTooMuchFormat, Display.Money(MaxAmount)));
            return;
        }

        var note = Description.Trim();
        if (note.Length > MaxDescriptionLength)
        {
            note = note[..MaxDescriptionLength];
        }

        IsSubmitting = true;
        try
        {
            await api.CreateTopUpAsync(new TopUpCreate(target.UserName, amount, note.Length == 0 ? null : note));
            haptics.Success();
            await dialogs.ToastAsync(string.Format(Display.Dutch, Texts.TopUpDoneFormat, Display.Money(amount), target.DisplayName));
            Completed?.Invoke(this, true);
        }
        catch (ApiException ex) when ((int)ex.StatusCode is >= 400 and < 500)
        {
            // Refused (unknown member, invalid amount): nothing was booked.
            logger.LogWarning(ex, "Topping up {UserId} was refused", target.UserId);
            haptics.Error();
            await dialogs.AlertAsync(Texts.Error, string.IsNullOrWhiteSpace(ex.Message) ? Texts.TopUpFailed : ex.Message);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // No answer or a server error: it may have been booked, and top-ups have no idempotency key.
            logger.LogWarning(ex, "Topping up {UserId} failed", target.UserId);
            haptics.Error();
            await dialogs.AlertAsync(Texts.Error, Texts.TopUpUnknown);
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    [RelayCommand]
    private void Cancel() => Completed?.Invoke(this, false);
}
