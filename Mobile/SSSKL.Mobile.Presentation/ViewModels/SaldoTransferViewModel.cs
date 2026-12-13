using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A transfer in the history: "Van Anna" (+) or "Naar Bram" (−), with the note.</summary>
public sealed record SaldoTransferRow(Guid Id, string Title, string AmountText, string DateText, string? Note, bool Incoming)
{
    public static SaldoTransferRow From(SaldoTransferItem t) => new(
        t.Id,
        string.Format(CultureInfo.InvariantCulture, t.Incoming ? Texts.SaldoTransferFromFormat : Texts.SaldoTransferToFormat,
            t.Incoming ? t.SenderName : t.RecipientName),
        (t.Incoming ? "+" : "−") + Display.Money(t.Amount),
        Display.DateTimeShort(t.CreatedOn),
        string.IsNullOrWhiteSpace(t.Message) ? null : t.Message.Trim(),
        t.Incoming);

    public bool HasNote => Note is not null;

    public string Description => Note is null ? $"{Title}, {AmountText}, {DateText}" : $"{Title}, {AmountText}, {Note}, {DateText}";
}

/// <summary>
/// "Saldo overmaken" (SPA orders/transfer): send part of your saldo to another member, and what you sent and
/// received. A transfer never takes you below zero; the API checks that, the page caps the amount at your saldo.
/// </summary>
public sealed partial class SaldoTransferViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IUserDialogs dialogs,
    IHaptics haptics,
    ILogger<SaldoTransferViewModel> logger) : PagedListViewModel<SaldoTransferRow>(dialogs, logger)
{
    /// <summary>The API refuses more in one transfer (a guard against typos).</summary>
    public const decimal MaxAmount = 1000m;
    public const int MaxMessageLength = 100;

    private string? _preselectId;
    /// <summary>The key of the transfer that may or may not have arrived; sending the same transfer again reuses it.</summary>
    private (string Fingerprint, string Key)? _pending;

    public ObservableCollection<SaldoTransferRecipient> Recipients { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    public partial SaldoTransferRecipient? SelectedRecipient { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    public partial string AmountText { get; set; } = "";

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaxText), nameof(CanTransfer), nameof(NoSaldo))]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    public partial decimal Balance { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanTransfer), nameof(NoSaldo))]
    public partial bool IsReadOnly { get; set; }

    [ObservableProperty]
    public partial string Saldo { get; set; } = "";

    [ObservableProperty]
    public partial bool IsSaldoNegative { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    public partial bool IsSending { get; set; }

    /// <summary>The most you can send: your saldo, capped at <see cref="MaxAmount"/>.</summary>
    public decimal Sendable => Math.Max(0, Math.Min(Balance, MaxAmount));

    public string MaxText => string.Format(CultureInfo.InvariantCulture, Texts.SaldoTransferMaxFormat, Display.Money(Sendable));

    /// <summary>The form shows: not a review account and some saldo to send.</summary>
    public bool CanTransfer => !IsReadOnly && Sendable > 0;

    /// <summary>"Je hebt nu geen saldo": shown instead of the form.</summary>
    public bool NoSaldo => !IsReadOnly && Sendable <= 0;

    /// <summary>The recipient to pick once the list is loaded (<c>?to=</c>).</summary>
    public void Initialize(string? recipientId) => _preselectId = recipientId;

    protected override async Task<(IReadOnlyList<SaldoTransferRow> Items, int Total)> FetchAsync(int skip, int take)
    {
        var page = await api.GetSaldoTransfersAsync(skip, take);
        return (page.Items.Select(SaldoTransferRow.From).ToList(), page.TotalCount);
    }

    protected override object KeyOf(SaldoTransferRow item) => item.Id;

    protected override async Task OnLoadedAsync()
    {
        ApplyUser(currentUser.User);
        try
        {
            ApplyUser(await currentUser.RefreshAsync());
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Refreshing the current user failed");
        }

        if (Recipients.Count > 0)
        {
            return;
        }
        try
        {
            foreach (var recipient in await api.GetSaldoTransferRecipientsAsync())
            {
                Recipients.Add(recipient);
            }
            if (_preselectId is { } id)
            {
                SelectedRecipient = Recipients.FirstOrDefault(r => r.Id == id);
                _preselectId = null;
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Loading the transfer recipients failed");
        }
    }

    /// <summary>Reads "2,50", "2.50" or "€ 2,50"; null when it isn't an amount with at most 2 decimals.</summary>
    public static decimal? ParseAmount(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var cleaned = text.Replace("€", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal)
            .Replace(" ", "", StringComparison.Ordinal);
        // One separator: either is the decimal comma/point. Thousands separators aren't needed below € 1.000.
        cleaned = cleaned.Replace(',', '.');
        if (cleaned.Count(c => c == '.') > 1 ||
            !decimal.TryParse(cleaned, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ||
            amount <= 0 || decimal.Round(amount, 2) != amount)
        {
            return null;
        }
        return amount;
    }

    private bool CanSend() => !IsSending && CanTransfer && SelectedRecipient is not null && !string.IsNullOrWhiteSpace(AmountText);

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        if (SelectedRecipient is not { } recipient)
        {
            return;
        }
        if (ParseAmount(AmountText) is not { } amount)
        {
            await Dialogs.AlertAsync(Texts.Error, Texts.SaldoTransferInvalidAmount);
            return;
        }
        if (amount > Sendable)
        {
            await Dialogs.AlertAsync(Texts.Error, Texts.SaldoTransferTooMuch);
            return;
        }

        var message = string.IsNullOrWhiteSpace(Message) ? null : Message.Trim();
        var confirmText = string.Format(CultureInfo.InvariantCulture, Texts.SaldoTransferConfirmFormat,
            Display.Money(amount), recipient.FullName, Display.Money(Balance - amount));
        if (!await Dialogs.ConfirmAsync(Texts.SaldoTransferConfirmTitle, confirmText, Texts.SaldoTransferSend, Texts.Cancel))
        {
            return;
        }

        var fingerprint = $"{recipient.Id}|{amount.ToString(CultureInfo.InvariantCulture)}|{message}";
        var key = _pending is { } pending && pending.Fingerprint == fingerprint ? pending.Key : Guid.NewGuid().ToString();
        _pending = (fingerprint, key);

        IsSending = true;
        try
        {
            var sent = await api.SendSaldoAsync(new SaldoTransferCreate { RecipientId = recipient.Id, Amount = amount, Message = message },
                key);
            _pending = null;
            haptics.Success();
            Items.Insert(0, SaldoTransferRow.From(sent));
            NotifyEmptyChanged();
            Balance -= amount;
            Saldo = Display.Money(Balance);
            IsSaldoNegative = Balance < 0;
            AmountText = "";
            Message = "";
            SelectedRecipient = null;
            await Dialogs.ToastAsync(string.Format(CultureInfo.InvariantCulture, Texts.SaldoTransferSentFormat,
                Display.Money(amount), recipient.FullName));
            await RefreshUserAsync();
        }
        catch (ApiException ex) when ((int)ex.StatusCode is >= 400 and < 500)
        {
            // Final for this transfer (not enough saldo, recipient gone): a new attempt gets a new key.
            _pending = null;
            haptics.Error();
            await Dialogs.AlertAsync(Texts.Error, string.IsNullOrWhiteSpace(ex.Message) ? Texts.SaldoTransferFailed : ex.Message);
            if (ex.StatusCode == HttpStatusCode.Conflict)
            {
                await RefreshUserAsync();
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // No answer or a server error: it may have arrived. Sending again reuses the key, so it is booked once.
            Logger.LogWarning(ex, "Sending saldo failed");
            haptics.Error();
            await Dialogs.AlertAsync(Texts.Error, Texts.SaldoTransferFailed);
        }
        finally
        {
            IsSending = false;
        }
    }

    private async Task RefreshUserAsync()
    {
        try
        {
            ApplyUser(await currentUser.RefreshAsync());
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Refreshing the current user failed");
        }
    }

    private void ApplyUser(CurrentUser? user)
    {
        if (user is null)
        {
            return;
        }
        Balance = user.Saldo;
        IsReadOnly = user.ReadOnly;
        Saldo = Display.Money(user.Saldo);
        IsSaldoNegative = user.Saldo < 0;
    }

    partial void OnMessageChanged(string value)
    {
        if (value.Length > MaxMessageLength)
        {
            Message = value[..MaxMessageLength];
        }
    }
}
