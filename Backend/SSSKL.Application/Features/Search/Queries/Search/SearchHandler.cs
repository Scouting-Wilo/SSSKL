using Mediator;
using SSSKL.Application.Features.Events;
using SSSKL.Application.Features.Quotes;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Search.Queries.Search;

internal sealed class SearchHandler(
    IApplicationUserRepository userRepository,
    IEventRepository eventRepository,
    IQuoteRepository quoteRepository,
    IProductRepository productRepository,
    IUserRoleProvider roleProvider,
    QuoteAccess quoteAccess,
    IFeatureSwitches features) : IRequestHandler<SearchQuery, SearchResultsDto>
{
    /// <summary>Shorter queries match nearly everything.</summary>
    public const int MinQueryLength = 2;

    /// <summary>Longer queries are cut.</summary>
    public const int MaxQueryLength = 100;

    public const int DefaultTake = 5;
    public const int MaxTake = 10;

    public async ValueTask<SearchResultsDto> Handle(SearchQuery request, CancellationToken cancellationToken)
    {
        var term = request.Query?.Trim() ?? string.Empty;
        if (term.Length > MaxQueryLength)
        {
            term = term[..MaxQueryLength].TrimEnd();
        }
        if (term.Length < MinQueryLength)
        {
            return new SearchResultsDto { Query = term };
        }

        var take = request.Take <= 0 ? DefaultTake : Math.Min(request.Take, MaxTake);
        var (userRoles, isAdmin) = await EventAccess.GetUserAccess(roleProvider, request.UserId);

        // One after the other: the quote repository shares the request's DbContext.
        var members = await userRepository.Search(term, take);
        // Switched-off features find nothing.
        var disabled = await features.GetDisabledAsync(cancellationToken);
        var events = disabled.Contains(AppFeatures.Events) ? [] : await eventRepository.Search(term, take, userRoles, isAdmin);
        var quotes = !disabled.Contains(AppFeatures.Quotes) && await quoteAccess.UserHasAccess(request.UserId)
            ? await quoteRepository.Search(term, take, userRoles, isAdmin)
            : [];
        var products = await productRepository.Search(term, take, availableOnly: !isAdmin);

        return new SearchResultsDto
        {
            Query = term,
            Members = members.Select(SearchMappings.ToSearchDto).ToList(),
            Events = events.Select(SearchMappings.ToSearchDto).ToList(),
            Quotes = quotes.Select(q => q.ToSearchDto(term)).ToList(),
            Products = products.Select(SearchMappings.ToSearchDto).ToList()
        };
    }
}
