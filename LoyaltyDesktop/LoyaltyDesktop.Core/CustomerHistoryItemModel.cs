using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record CustomerHistoryItemModel(Guid Id, int CustomerId, int? PurchaseId, string OperationType, decimal Amount, decimal BalanceBefore, decimal BalanceAfter, string Source, string Description, string? PerformedBy, string? PerformedRole, DateTime CreatedAt)
{
    public string OperationDisplay => OperationType switch
    {
        "Accrual" => "Начисление",
        "Redeem" => "Списание",
        "ManualAdjustment" => "Ручная корректировка",
        "ManualAccrual" => "Ручное начисление",
        "ManualRedeem" => "Ручное списание",
        "RedeemRollback" => "Возврат списания",
        "AccrualRollback" => "Отмена начисления",
        _ => OperationType
    };

    public string SourceDisplay => Source switch
    {
        "Purchase" => "Покупка",
        "Manual" => "Ручная операция",
        "ManualAdjustment" => "Ручная операция",
        "Rollback" => "Отмена покупки",
        _ => Source
    };

    public string WorkerDisplay => string.IsNullOrWhiteSpace(PerformedBy) ? "—" : $"№{PerformedBy}";
}
