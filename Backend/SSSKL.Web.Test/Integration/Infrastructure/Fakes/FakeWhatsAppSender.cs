using System.Collections.Concurrent;
using SSSKL.Contracts.Services;

namespace SSSKL.Web.Test.Integration.Infrastructure.Fakes;

/// <summary>Records WhatsApp payment requests instead of sending them. Configured unless a test says otherwise.</summary>
public sealed class FakeWhatsAppSender : IWhatsAppSender
{
    private readonly ConcurrentQueue<SentWhatsApp> _sent = new();

    public bool IsConfigured { get; set; } = true;

    /// <summary>Numbers (E.164) WhatsApp "refuses", as if they weren't on WhatsApp.</summary>
    public ConcurrentDictionary<string, bool> RefusedNumbers { get; } = new();

    public IReadOnlyCollection<SentWhatsApp> Sent => _sent.ToArray();

    public Task<WhatsAppSendResult> SendPaymentRequestAsync(string phoneNumber, IReadOnlyList<string> bodyParameters, CancellationToken cancellationToken = default)
    {
        if (RefusedNumbers.ContainsKey(phoneNumber))
            return Task.FromResult(WhatsAppSendResult.Failed("Dit nummer is niet bereikbaar via WhatsApp."));

        _sent.Enqueue(new SentWhatsApp(phoneNumber, bodyParameters.ToList()));
        return Task.FromResult(WhatsAppSendResult.Sent($"wamid.{Guid.NewGuid():N}"));
    }
}

public sealed record SentWhatsApp(string PhoneNumber, IReadOnlyList<string> BodyParameters);
