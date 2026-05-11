using System.Text;
using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyServer.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Manager)]
[Route("api/reports")]
public sealed class ReportsController : ControllerBase
{
    private readonly ReportsService _reportsService;

    public ReportsController(ReportsService reportsService)
    {
        _reportsService = reportsService;
    }

    [HttpGet("customer-activity")]
    public async Task<IActionResult> CustomerActivity([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken)
        => Ok(await _reportsService.GetCustomerActivityAsync(NormalizeFrom(from), NormalizeTo(to), cancellationToken));

    [HttpGet("customer-activity/export")]
    public async Task<IActionResult> ExportCustomerActivity([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken)
    {
        var csv = await _reportsService.ExportCustomerActivityCsvAsync(NormalizeFrom(from), NormalizeTo(to), cancellationToken);
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
        return File(bytes, "text/csv; charset=utf-8", "buyer-activity.csv");
    }

    private static DateTime? NormalizeFrom(DateTime? value) => value?.ToUniversalTime();
    private static DateTime? NormalizeTo(DateTime? value) => value?.ToUniversalTime();
}
