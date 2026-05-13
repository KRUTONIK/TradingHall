using System.Globalization;
using System.Text;

namespace LoyaltyDesktop.Core;

public sealed class PurchaseOperationCoordinator
{
    public bool IsWorkstationReady { get; private set; }
    public PendingPurchaseModel? CurrentPurchase { get; private set; }
    public CustomerCardModel? SelectedCustomer { get; private set; }

    public bool CanSearchCustomer => IsWorkstationReady;
    public bool CanOpenHistory => SelectedCustomer is not null;
    public bool CanExecuteManualOperations => SelectedCustomer is not null;
    public bool CanCalculate => IsWorkstationReady && CurrentPurchase is not null && SelectedCustomer is not null;
    public bool CanFinalize => IsWorkstationReady && CurrentPurchase is not null && SelectedCustomer is not null;

    public void SetWorkstationReady(bool ready) => IsWorkstationReady = ready;
    public void AttachPurchase(PendingPurchaseModel purchase) => CurrentPurchase = purchase;
    public void SelectCustomer(CustomerCardModel? customer) => SelectedCustomer = customer;
    public void ClearCustomer() => SelectedCustomer = null;
    public void ClearPurchase() => CurrentPurchase = null;
    public void ResetWorkflowState() => CurrentPurchase = null;
}
