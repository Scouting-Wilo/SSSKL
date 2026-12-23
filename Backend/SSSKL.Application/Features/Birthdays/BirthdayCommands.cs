using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Birthdays;

/// <summary>The member's own birthday.</summary>
public sealed record GetBirthdayQuery(string UserId) : IRequest<BirthdayDto>;

/// <summary>Sets the member's birthday (day and month), or clears it when both are null.</summary>
public sealed record SetBirthdayCommand(string UserId, int? Day, int? Month) : IRequest<BirthdayDto>;

/// <summary>First names of the members whose birthday is today, for the live display (anonymous).</summary>
public sealed record GetBirthdayGreetingsQuery : IRequest<IList<BirthdayGreetingDto>>;
