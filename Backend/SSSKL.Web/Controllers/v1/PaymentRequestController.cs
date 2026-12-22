using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.PaymentRequests.Commands.SendPaymentRequests;
using SSSKL.Application.Features.PaymentRequests.Queries.GetPaymentRequestOverview;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

/// <summary>Payment requests on WhatsApp, sent from the club's WhatsApp Business number (admin page "Betaalverzoeken").</summary>
[Authorize(Roles = "Admin")]
[Route("v1/[controller]")]
[ApiController]
public class PaymentRequestController(ISender sender) : ControllerBase
{
    // GET v1/paymentrequest
    [HttpGet]
    public async Task<ActionResult<PaymentRequestOverviewDto>> GetOverview()
        => Ok(await sender.Send(new GetPaymentRequestOverviewQuery(), HttpContext.RequestAborted));

    // POST v1/paymentrequest
    [HttpPost]
    public async Task<ActionResult<PaymentRequestResultDto>> Send([FromBody] PaymentRequestCreateDto? dto)
    {
        if (dto == null) return BadRequest();
        return Ok(await sender.Send(new SendPaymentRequestsCommand(dto), HttpContext.RequestAborted));
    }
}
