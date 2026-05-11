using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Models.Auth;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.State;
using Microsoft.AspNetCore.Mvc;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly ErpClient _erpClient;
    private readonly CashDeskSessionState _sessionState;
    private readonly ICashOperationLogger _operationLogger;

    public AuthController(
        ErpClient erpClient,
        CashDeskSessionState sessionState,
        ICashOperationLogger? operationLogger = null)
    {
        _erpClient = erpClient;
        _sessionState = sessionState;
        _operationLogger = operationLogger ?? NoopCashOperationLogger.Instance;
    }

    [HttpPost("login-cashier")]
    public async Task<IActionResult> LoginCashier([FromBody] LoginCashierRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { error = "Логин и пароль обязательны" });
        }

        try
        {
            var response = await _erpClient.LoginCashierAsync(request, cancellationToken);
            if (string.IsNullOrWhiteSpace(response.AccessToken))
            {
                return BadRequest(new { error = "Не получилось получить токен кассира" });
            }

            _sessionState.SetCashier(response.AccessToken, request.Login, response.DisplayName, response.Role);
            await _operationLogger.LogAsync(
                "Login",
                "Кассир вошёл в систему",
                details: new { request.Login, response.Role },
                cancellationToken: cancellationToken);

            return Ok(response);
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message });
        }
    }
}
