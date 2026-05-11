using LoyaltyServer.Infrastructure.Workstation;
using LoyaltyServer.Application.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LoyaltyServer.Infrastructure.Startup;

public sealed class WorkstationAttachHostedService : BackgroundService
{
    private readonly ITradingHallErpClient _erpGateway;
    private readonly WorkstationCodeProvider _workstationCodeProvider;
    private readonly ILogger<WorkstationAttachHostedService> _logger;

    public WorkstationAttachHostedService(
        ITradingHallErpClient erpGateway,
        WorkstationCodeProvider workstationCodeProvider,
        ILogger<WorkstationAttachHostedService> logger)
    {
        _erpGateway = erpGateway;
        _workstationCodeProvider = workstationCodeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _erpGateway.AttachWorkstationAsync(
                    _workstationCodeProvider.GetWorkstationCode(),
                    _workstationCodeProvider.GetMachineName(),
                    stoppingToken);

                _logger.LogInformation("Loyalty workstation attached: {Code}", _workstationCodeProvider.GetWorkstationCode());
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Attach loyalty workstation retry.");
                await Task.Delay(3000, stoppingToken);
            }
        }
    }
}
