using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Models;
using TradingHallERP.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace TradingHallERP.Application.Services;

public sealed class WorkstationService
{
    private readonly IErpDbContext _dbContext;
    private readonly IQueueProvisioner _queueProvisioner;

    public WorkstationService(IErpDbContext dbContext, IQueueProvisioner queueProvisioner)
    {
        _dbContext = dbContext;
        _queueProvisioner = queueProvisioner;
    }

    public async Task<EnsureWorkstationResponse> EnsureAsync(EnsureWorkstationRequest request, CancellationToken cancellationToken)
    {
        var workstation = await _dbContext.Workstations
            .FirstOrDefaultAsync(x => x.WorkstationCode == request.WorkstationCode, cancellationToken);

        if (workstation is null)
        {
            workstation = new Workstation
            {
                WorkstationCode = request.WorkstationCode,
                MachineName = request.MachineName,
                CashdeskAttached = false,
                LoyaltyAttached = false,
                LastSeenAt = DateTime.UtcNow,
                State = "Pending"
            };

            _dbContext.Workstations.Add(workstation);
        }

        workstation.MachineName = request.MachineName;
        workstation.LastSeenAt = DateTime.UtcNow;

        if (string.Equals(request.ClientType, "cashdesk", StringComparison.OrdinalIgnoreCase))
        {
            workstation.CashdeskAttached = true;
            await _queueProvisioner.EnsureWorkstationQueueAsync(request.WorkstationCode, cancellationToken);
        }

        if (string.Equals(request.ClientType, "loyalty-module", StringComparison.OrdinalIgnoreCase))
        {
            workstation.LoyaltyAttached = true;
            await _queueProvisioner.EnsureWorkstationQueueAsync(request.WorkstationCode, cancellationToken);
        }

        workstation.State = workstation.CashdeskAttached && workstation.LoyaltyAttached ? "Ready" : "Pending";

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new EnsureWorkstationResponse(
            workstation.WorkstationCode,
            $"desktop.receipts.{workstation.WorkstationCode}",
            workstation.State == "Ready");
    }
}
