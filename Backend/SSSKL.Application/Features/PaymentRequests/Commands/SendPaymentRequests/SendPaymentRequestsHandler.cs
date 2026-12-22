using System.Globalization;
using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Application.Util;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.PaymentRequests.Commands.SendPaymentRequests;

/// <summary>
/// One template message per member: {{1}} first name, {{2}} the amount asked, {{3}} the current saldo. A member it
/// can't go to (no phone number, nothing owed, WhatsApp refused it) is reported back; the others are still sent.
/// </summary>
internal sealed class SendPaymentRequestsHandler(
    IApplicationUserRepository userRepository,
    IWhatsAppSender whatsApp,
    IAuditLog auditLog) : IRequestHandler<SendPaymentRequestsCommand, PaymentRequestResultDto>
{
    /// <summary>More than the club has members; keeps one request from running for minutes.</summary>
    public const int MaxMembers = 250;
    public const decimal MaxAmount = 1000m;

    public const string NotConfiguredMessage =
        "WhatsApp is nog niet ingesteld op de server. Zie docs/whatsapp.md voor de koppeling met WhatsApp Business.";
    public const string IneligibleMessage =
        "Alleen actieve leden kunnen een betaalverzoek krijgen (geen gearchiveerde, nog niet goedgekeurde, kiosk- of reviewaccounts).";
    public const string NoPhoneNumberError = "Geen telefoonnummer.";
    public const string InvalidPhoneNumberError = "Ongeldig telefoonnummer.";
    public const string NothingOwedError = "Saldo is niet negatief.";

    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");

    public async ValueTask<PaymentRequestResultDto> Handle(SendPaymentRequestsCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var userIds = (request.UserIds ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        if (userIds.Count == 0)
            throw new ArgumentException("Kies minstens één lid.");
        if (userIds.Count > MaxMembers)
            throw new ArgumentException($"Stuur aan hoogstens {MaxMembers} leden tegelijk.");
        if (request.Amount is { } fixedAmount && (fixedAmount <= 0 || fixedAmount > MaxAmount || decimal.Round(fixedAmount, 2) != fixedAmount))
            throw new ArgumentException($"Het bedrag moet tussen € 0,01 en € {MaxAmount:N0} liggen, met hoogstens 2 decimalen.");
        if (!whatsApp.IsConfigured)
            throw new ConflictException(NotConfiguredMessage);

        var eligible = (await userRepository.GetConsumerIds()).ToHashSet();
        if (userIds.Any(id => !eligible.Contains(id)))
            throw new ArgumentException(IneligibleMessage);

        var users = await userRepository.GetByIds(userIds);
        if (users.Count != userIds.Count)
            throw new ArgumentException(IneligibleMessage);

        var results = new List<PaymentRequestResultItemDto>();
        foreach (var user in users.OrderBy(u => u.FullName, StringComparer.CurrentCultureIgnoreCase))
        {
            results.Add(await SendAsync(user, request.Amount, cancellationToken));
        }

        return new PaymentRequestResultDto
        {
            SentCount = results.Count(r => r.Sent),
            FailedCount = results.Count(r => !r.Sent),
            Results = results
        };
    }

    private async Task<PaymentRequestResultItemDto> SendAsync(ApplicationUser user, decimal? fixedAmount, CancellationToken cancellationToken)
    {
        var amount = fixedAmount ?? Math.Max(0m, -user.Saldo);
        var result = new PaymentRequestResultItemDto { UserId = user.Id, FullName = user.FullName, Amount = amount };

        if (amount <= 0)
            return Fail(result, NothingOwedError);
        if (string.IsNullOrWhiteSpace(user.PhoneNumber))
            return Fail(result, NoPhoneNumberError);

        string phoneNumber;
        try
        {
            // Numbers typed before they were checked may be in any notation, or no number at all
            phoneNumber = PhoneNumbers.Normalize(user.PhoneNumber)!;
        }
        catch (ArgumentException)
        {
            return Fail(result, InvalidPhoneNumberError);
        }

        var sent = await whatsApp.SendPaymentRequestAsync(
            phoneNumber,
            [FirstName(user), FormatMoney(amount), FormatMoney(user.Saldo)],
            cancellationToken);
        if (!sent.Success)
            return Fail(result, sent.Error ?? "WhatsApp heeft het bericht geweigerd.");

        await auditLog.RecordAsync(new AuditRecord(AuditActions.TopUpPaymentRequested, "User", user.Id, user.FullName)
        {
            TargetUserId = user.Id,
            TargetUserName = user.FullName,
            After = new { amount, saldo = user.Saldo, messageId = sent.MessageId }
        }, cancellationToken);

        result.Sent = true;
        return result;
    }

    private static PaymentRequestResultItemDto Fail(PaymentRequestResultItemDto result, string error)
    {
        result.Error = error;
        return result;
    }

    internal static string FirstName(ApplicationUser user) =>
        !string.IsNullOrWhiteSpace(user.Name) ? user.Name.Trim()
        : !string.IsNullOrWhiteSpace(user.FullName) ? user.FullName
        : user.UserName ?? "lid";

    /// <summary>"€ 12,50", "€ -3,00".</summary>
    internal static string FormatMoney(decimal amount) => amount.ToString("C", Dutch);
}
