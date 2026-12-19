using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.TopUps.Commands.CreateTopUp;

/// <summary>Tops up a member's saldo, booked by an admin.</summary>
/// <param name="Description">Optional note for the saldo history; blank is stored as none.</param>
public sealed record CreateTopUpCommand(string UserName, decimal Saldo, string? Description = null) : IRequest<TopUpDto>;
