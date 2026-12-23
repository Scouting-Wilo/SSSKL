using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.Admin.Queries.GetAdminTodo;
using SSSKL.Application.Features.Admin.Queries.GetTreasury;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

/// <summary>Admin overviews: what waits for an admin ("Te doen") and the treasurer's figures ("Penningmeester").</summary>
[Authorize(Roles = "Admin")]
[Route("v1/[controller]")]
[ApiController]
public class AdminController(ISender sender) : ControllerBase
{
    // GET v1/admin/todo
    [HttpGet("todo")]
    public async Task<ActionResult<AdminTodoDto>> GetTodo() => Ok(await sender.Send(new GetAdminTodoQuery()));

    // GET v1/admin/treasury?months=12
    [HttpGet("treasury")]
    public async Task<ActionResult<TreasuryDto>> GetTreasury([FromQuery] int months = GetTreasuryQuery.DefaultMonths) =>
        Ok(await sender.Send(new GetTreasuryQuery(months)));
}
