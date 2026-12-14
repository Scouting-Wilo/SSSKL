using System.Security.Cryptography;
using Mediator;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Events.Commands.ResetCalendarFeed;

internal sealed class GetCalendarFeedTokenHandler(IApplicationUserRepository userRepository)
    : IRequestHandler<GetCalendarFeedTokenCommand, string>
{
    public async ValueTask<string> Handle(GetCalendarFeedTokenCommand request, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetById(request.UserId);
        if (!request.Reset && !string.IsNullOrEmpty(user.CalendarFeedToken))
            return user.CalendarFeedToken;

        var token = NewToken();
        await userRepository.SetCalendarFeedToken(user.Id, token);
        return token;
    }

    /// <summary>256 random bits, URL-safe base64 (43 characters).</summary>
    internal static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
