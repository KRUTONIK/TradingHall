using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class DesktopServiceContractTests
{
    [Fact]
    public async Task Reports_service_should_request_csv_from_server_not_build_locally()
    {
        var api = new SpyReportsApiClient();
        var session = new SessionContext();
        session.Set(new SessionToken("token-1", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var service = new ReportsService(api, session);
        var from = DateTime.UtcNow.Date;
        var to = from.AddDays(1);

        var csv = await service.ExportCsvAsync(from, to, CancellationToken.None);

        Assert.Equal("server-csv", csv);
        Assert.Equal(1, api.ExportCalls);
        Assert.Equal(0, api.ReportCalls);
        Assert.Equal("token-1", api.LastToken);
        Assert.Equal(from, api.LastFrom);
        Assert.Equal(to, api.LastTo);
    }

    [Fact]
    public async Task Reports_service_should_require_active_session_for_export()
    {
        var service = new ReportsService(new SpyReportsApiClient(), new SessionContext());
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportCsvAsync(null, null, CancellationToken.None));
    }

    [Fact]
    public async Task Customer_service_should_validate_before_calling_api()
    {
        var api = new CountingCustomersApiClient();
        var session = CreateSession();
        var service = new CustomerCardService(api, new FakeOffersApiClient(), session, new InputValidator());

        await Assert.ThrowsAsync<DesktopApiException>(() => service.SearchByPhoneAsync("bad", CancellationToken.None));

        Assert.Equal(0, api.GetByPhoneCalls);
    }

    [Fact]
    public async Task Customer_service_should_send_valid_manual_adjustment_to_api()
    {
        var api = new CountingCustomersApiClient();
        var session = CreateSession("Manager");
        var service = new CustomerCardService(api, new FakeOffersApiClient(), session, new InputValidator());

        var result = await service.AdjustBalanceAsync("+79990001122", 5m, "Компенсация", CancellationToken.None);

        Assert.Equal(1, api.AdjustCalls);
        Assert.Equal(505m, result.BonusBalance);
    }

    [Fact]
    public async Task Purchase_workflow_should_validate_before_calling_calculate_api()
    {
        var sales = new CountingSalesApiClient();
        var session = CreateSession();
        var service = new PurchaseWorkflowService(sales, new FakeReceiptPrinterAdapter(), new DesktopClientOptions(), session, new InputValidator());

        await Assert.ThrowsAsync<DesktopApiException>(() => service.CalculatePurchaseAsync("POS-01", "+79990001122", 100m, null, 0m, new[] { new PurchaseItemInput(1, 1m, 99m, 1) }, CancellationToken.None));

        Assert.Equal(0, sales.CalculateCalls);
    }

    [Fact]
    public async Task Purchase_workflow_should_print_coupon_after_confirm()
    {
        var printer = new FakeReceiptPrinterAdapter();
        var session = CreateSession();
        var service = new PurchaseWorkflowService(new FakeSalesApiClient(), printer, new DesktopClientOptions { WorkstationCode = "WS-01" }, session, new InputValidator());

        var result = await service.ConfirmPurchaseAsync(101, CancellationToken.None);

        Assert.Equal("Confirmed", result.Status);
        Assert.NotNull(printer.LastCoupon);
        Assert.Equal("NEXT100", printer.LastCoupon!.CouponCode);
    }

    [Fact]
    public async Task Settings_service_should_reject_cashier_when_saving_offer()
    {
        var session = CreateSession("Cashier");
        var service = new LoyaltySettingsService(new FakeOffersApiClient(), new FakeReferenceDataApiClient(), session, new RoleAccessService(), new InputValidator());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveOfferAsync(ValidOffer(), CancellationToken.None));
    }

    [Fact]
    public async Task Settings_service_should_validate_offer_before_calling_api()
    {
        var offers = new CountingOffersApiClient();
        var session = CreateSession("Manager");
        var service = new LoyaltySettingsService(offers, new FakeReferenceDataApiClient(), session, new RoleAccessService(), new InputValidator());

        await Assert.ThrowsAsync<DesktopApiException>(() => service.SaveOfferAsync(ValidOffer() with { DiscountType = "Percent", DiscountValue = 101m }, CancellationToken.None));

        Assert.Equal(0, offers.CreateCalls);
        Assert.Equal(0, offers.UpdateCalls);
    }

    [Fact]
    public async Task Settings_service_should_create_new_offer_for_manager()
    {
        var offers = new CountingOffersApiClient();
        var session = CreateSession("Manager");
        var service = new LoyaltySettingsService(offers, new FakeReferenceDataApiClient(), session, new RoleAccessService(), new InputValidator());

        var saved = await service.SaveOfferAsync(ValidOffer(), CancellationToken.None);

        Assert.Equal(1, offers.CreateCalls);
        Assert.Equal(0, offers.UpdateCalls);
        Assert.True(saved.Id > 0);
    }

    private static SessionContext CreateSession(string role = "Cashier")
    {
        var session = new SessionContext();
        session.Set(new SessionToken("token-1", DateTime.UtcNow.AddHours(1), role, role.ToLowerInvariant()));
        return session;
    }

    private static PersonalOfferModel ValidOffer() => new(
        0,
        "Active",
        null,
        null,
        "Акция",
        "Описание",
        DateTime.UtcNow.AddDays(-1),
        DateTime.UtcNow.AddDays(1),
        "Fixed",
        10m,
        "Fixed",
        1m,
        "AllReceipt",
        null,
        null,
        0m);

    private sealed class SpyReportsApiClient : IReportsApiClient
    {
        public int ReportCalls { get; private set; }
        public int ExportCalls { get; private set; }
        public string? LastToken { get; private set; }
        public DateTime? LastFrom { get; private set; }
        public DateTime? LastTo { get; private set; }

        public Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
        {
            ReportCalls++;
            return Task.FromResult<IReadOnlyCollection<BuyerActivityReportRowModel>>(Array.Empty<BuyerActivityReportRowModel>());
        }

        public Task<string> ExportBuyerActivityCsvAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
        {
            ExportCalls++;
            LastToken = token;
            LastFrom = fromUtc;
            LastTo = toUtc;
            return Task.FromResult("server-csv");
        }
    }

    private sealed class CountingCustomersApiClient : ICustomersApiClient
    {
        public int GetByPhoneCalls { get; private set; }
        public int AdjustCalls { get; private set; }
        private CustomerCardModel _customer = new(1, "+79990001122", "Иван", 500m);

        public Task<CustomerCardModel> RegisterAsync(string phone, string name, CancellationToken cancellationToken)
            => Task.FromResult(new CustomerCardModel(2, phone, name, 0m));

        public Task<CustomerCardModel> GetByPhoneAsync(string phone, string token, CancellationToken cancellationToken)
        {
            GetByPhoneCalls++;
            return Task.FromResult(_customer);
        }

        public Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<CustomerHistoryItemModel>>(Array.Empty<CustomerHistoryItemModel>());

        public Task<OperationMessageModel> RequestPhoneChangeAsync(string oldPhone, string name, string newPhone, string token, CancellationToken cancellationToken)
            => Task.FromResult(new OperationMessageModel("code_sent", newPhone, 300));

        public Task<CustomerCardModel> ConfirmPhoneChangeAsync(string oldPhone, string name, string newPhone, string code, string token, CancellationToken cancellationToken)
            => Task.FromResult(_customer with { Phone = newPhone });

        public Task<TerminalInfoModel> GetTerminalInfoAsync(string phone, string token, CancellationToken cancellationToken)
            => Task.FromResult(new TerminalInfoModel(_customer.Name, _customer.Phone, _customer.BonusBalance, "OK"));

        public Task<CustomerCardModel> AdjustBalanceAsync(string phone, decimal delta, string reason, string token, CancellationToken cancellationToken)
        {
            AdjustCalls++;
            _customer = _customer with { BonusBalance = _customer.BonusBalance + delta };
            return Task.FromResult(_customer);
        }
    }

    private sealed class CountingSalesApiClient : ISalesApiClient
    {
        public int CalculateCalls { get; private set; }

        public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
            => Task.FromResult(new EnsureWorkstationModel(workstationCode, "queue", true));

        public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
        {
            CalculateCalls++;
            return Task.FromResult(new PurchaseLoyaltyResultModel(1, "Calculated", request.InitialAmount, 0m, 0m, 0m, null, null, Array.Empty<int>()));
        }

        public Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
            => Task.FromResult(new WorkflowOperationModel(receiptId, "Confirmed", "OK"));

        public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
            => Task.FromResult(new WorkflowOperationModel(receiptId, "RolledBack", reason));

        public Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
            => Task.FromResult(new ReceiptStatusModel(receiptId, "Calculated", "POS", 1m, 1m, 0m, null, null, null));
    }

    private sealed class CountingOffersApiClient : IOffersApiClient
    {
        public int CreateCalls { get; private set; }
        public int UpdateCalls { get; private set; }

        public Task<IReadOnlyCollection<PersonalOfferModel>> GetActiveAsync(string phone, string token, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<PersonalOfferModel>>(Array.Empty<PersonalOfferModel>());

        public Task<IReadOnlyCollection<PersonalOfferModel>> GetCatalogAsync(string token, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<PersonalOfferModel>>(Array.Empty<PersonalOfferModel>());

        public Task<PersonalOfferModel> CreateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
        {
            CreateCalls++;
            return Task.FromResult(offer with { Id = 1 });
        }

        public Task<PersonalOfferModel> UpdateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
        {
            UpdateCalls++;
            return Task.FromResult(offer);
        }

        public Task ArchiveAsync(int id, string token, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
