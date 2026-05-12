using Microsoft.AspNetCore.Http;

namespace CashDeskServer.Api.Workstation;

public sealed class WorkstationCodeProvider
{
    public const string WorkstationCodeHeader = "X-Workstation-Code";
    public const string MachineNameHeader = "X-Machine-Name";

    private readonly IHttpContextAccessor? _httpContextAccessor;

    public WorkstationCodeProvider(IConfiguration configuration, IHttpContextAccessor? httpContextAccessor = null)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string GetWorkstationCode()
    {
        var headerValue = _httpContextAccessor?.HttpContext?.Request.Headers[WorkstationCodeHeader].FirstOrDefault();
        return string.IsNullOrWhiteSpace(headerValue) ? string.Empty : headerValue.Trim();
    }

    public string GetMachineName()
    {
        var headerValue = _httpContextAccessor?.HttpContext?.Request.Headers[MachineNameHeader].FirstOrDefault();
        return string.IsNullOrWhiteSpace(headerValue) ? Environment.MachineName : headerValue.Trim();
    }
}
