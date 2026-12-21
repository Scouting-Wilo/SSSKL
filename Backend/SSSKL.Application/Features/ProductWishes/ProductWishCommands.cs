using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.ProductWishes;

/// <summary>The wishes with a status (<c>open</c> by default, or <c>added</c>, <c>declined</c>, <c>all</c>), most votes first.</summary>
public sealed record GetProductWishesQuery(string UserId, string? Status = null) : IRequest<ProductWishListDto>;

/// <summary>Adds a wish with the creator's own vote.</summary>
public sealed record CreateProductWishCommand(string UserId, string Name, string? Note) : IRequest<ProductWishDto>;

/// <summary>Adds or removes the user's vote on an open wish and returns the wish.</summary>
public sealed record ToggleProductWishVoteCommand(Guid Id, string UserId) : IRequest<ProductWishDto>;

/// <summary>The creator deletes their own open wish; admins any wish.</summary>
public sealed record DeleteProductWishCommand(Guid Id, string UserId) : IRequest;

/// <summary>Admins mark a wish as added, declined or open again.</summary>
public sealed record SetProductWishStatusCommand(Guid Id, string UserId, string Status) : IRequest<ProductWishDto>;
