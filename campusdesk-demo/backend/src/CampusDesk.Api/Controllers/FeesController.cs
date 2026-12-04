using CampusDesk.Api.Auth;
using CampusDesk.Infrastructure.Services;
using CampusDesk.Models.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusDesk.Api.Controllers;

[ApiController]
[Route("api/fees")]
[Authorize]
public sealed class FeesController : ControllerBase
{
    private readonly IFeeService _fees;

    public FeesController(IFeeService fees) => _fees = fees;

    [HttpGet]
    public async Task<IActionResult> ListFees(CancellationToken ct)
        => Ok(await _fees.ListFeesAsync(HttpContext.GetCurrentUser(), ct));

    [HttpPost]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> CreateFee([FromBody] FeeCreateRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _fees.CreateFeeAsync(request, HttpContext.GetCurrentUser(), ct));

    [HttpPut("{feeId:int}")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> UpdateFee(int feeId, [FromBody] FeeUpdateRequest request, CancellationToken ct)
        => Ok(await _fees.UpdateFeeAsync(feeId, request, HttpContext.GetCurrentUser(), ct));

    [HttpPost("{feeId:int}/pay-demo")]
    [Authorize(Roles = "student")]
    public async Task<IActionResult> ProcessDemoPayment(int feeId, [FromBody] SimulatedPaymentRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _fees.ProcessDemoPaymentAsync(feeId, request, HttpContext.GetCurrentUser(), ct));
}
