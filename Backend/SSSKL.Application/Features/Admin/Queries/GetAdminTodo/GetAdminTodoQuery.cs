using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Admin.Queries.GetAdminTodo;

/// <summary>What waits for an admin: pending accounts, open corrections and product wishes, low stock, members below the minimum saldo.</summary>
public sealed record GetAdminTodoQuery : IRequest<AdminTodoDto>;
