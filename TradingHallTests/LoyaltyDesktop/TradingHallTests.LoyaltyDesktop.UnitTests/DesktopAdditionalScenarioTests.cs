using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class DesktopAdditionalScenarioTests
{
    [Fact]
    public void SessionContext_should_treat_expired_token_as_unauthenticated_and_clear_session()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("old", DateTime.UtcNow.AddSeconds(-1), "Manager", "manager"));

        Assert.False(session.IsAuthenticated);
        Assert.Equal("Manager", session.Role);

        session.Clear();
        Assert.False(session.IsAuthenticated);
        Assert.Equal(string.Empty, session.Role);
    }

    [Fact]
    public async Task FileTokenStore_should_roundtrip_full_session_token_and_clear_file()
    {
        var path = Path.Combine(Path.GetTempPath(), $"loyalty-session-{Guid.NewGuid():N}.json");
        var store = new FileTokenStore(path);
        var token = new SessionToken("jwt", DateTime.UtcNow.AddHours(1), "Manager", "manager")
        {
            ActorId = "42",
            DisplayName = "Мария Менеджер"
        };

        await store.SaveAsync(token, CancellationToken.None);
        var restored = await store.LoadAsync(CancellationToken.None);
        await store.ClearAsync(CancellationToken.None);
        var afterClear = await store.LoadAsync(CancellationToken.None);

        Assert.NotNull(restored);
        Assert.Equal("jwt", restored!.AccessToken);
        Assert.Equal("Manager", restored.Role);
        Assert.Equal("42", restored.ActorId);
        Assert.Equal("Мария Менеджер", restored.DisplayName);
        Assert.Null(afterClear);
        Assert.False(File.Exists(path));
    }

    [Theory]
    [InlineData("+79990001122")]
    [InlineData("89990001122")]
    [InlineData("  +79990001122  ")]
    public void InputValidator_should_accept_valid_phone_shapes(string phone)
    {
        new InputValidator().ValidatePhone(phone);
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("7999+001122")]
    [InlineData("+7999 001122")]
    public void InputValidator_should_reject_invalid_phone_shapes(string phone)
    {
        var ex = Assert.Throws<DesktopApiException>(() => new InputValidator().ValidatePhone(phone));
        Assert.Equal("validation_failed", ex.Code);
    }

    [Fact]
    public void InputValidator_should_allow_receipt_sum_difference_within_one_kopeck()
    {
        var validator = new InputValidator();
        validator.ValidateLoyaltyCalculation(
            "POS-01",
            100.01m,
            0m,
            new[] { new PurchaseItemInput(1, 1m, 100m, 10) });
    }

    [Theory]
    [InlineData("Product", null, null)]
    [InlineData("Category", null, null)]
    public void InputValidator_should_reject_offer_without_required_target(string applicability, int? productId, int? categoryId)
    {
        var offer = ValidOffer() with { Applicability = applicability, TargetProductId = productId, TargetCategoryId = categoryId };

        var ex = Assert.Throws<DesktopApiException>(() => new InputValidator().ValidateOffer(offer));

        Assert.Equal("validation_failed", ex.Code);
    }

    [Fact]
    public void InputValidator_should_reject_coupon_without_owner_phone_or_owner_id()
    {
        var offer = ValidOffer() with { Code = "VIP100", OwnerCustomerId = null, OwnerCustomerPhone = null };

        var ex = Assert.Throws<DesktopApiException>(() => new InputValidator().ValidateOffer(offer));

        Assert.Contains("телефон покупателя", ex.Message);
    }

    [Fact]
    public void WorkflowOperationModel_should_prefer_coupon_collection_over_legacy_single_coupon()
    {
        var legacy = new CouponModel("OLD", "Старый", DateTime.UtcNow.AddDays(1));
        var first = new CouponModel("FIRST", "Первый", DateTime.UtcNow.AddDays(2));
        var second = new CouponModel("SECOND", "Второй", DateTime.UtcNow.AddDays(3));
        var result = new WorkflowOperationModel(10, "Confirmed", "ok", legacy, new[] { first, second });

        Assert.Equal(new[] { "FIRST", "SECOND" }, result.CouponsToPrint.Select(x => x.CouponCode).ToArray());
    }

    [Fact]
    public void PurchaseOperationCoordinator_should_guard_available_actions_by_workstation_purchase_and_customer_state()
    {
        var coordinator = new PurchaseOperationCoordinator();
        Assert.False(coordinator.CanSearchCustomer);
        Assert.False(coordinator.CanCalculate);

        coordinator.SetWorkstationReady(true);
        coordinator.AttachPurchase(new PendingPurchaseModel(1, "POS", "WS", 100m, new[] { new PurchaseItemInput(1, 1m, 100m, 10) }, DateTime.UtcNow));
        Assert.True(coordinator.CanSearchCustomer);
        Assert.False(coordinator.CanCalculate);

        coordinator.SelectCustomer(new CustomerCardModel(1, "+79990001122", "Иван", 100m));
        Assert.True(coordinator.CanCalculate);
        Assert.True(coordinator.CanFinalize);
        Assert.True(coordinator.CanOpenHistory);

        coordinator.ClearCustomer();
        Assert.False(coordinator.CanCalculate);
        Assert.False(coordinator.CanOpenHistory);

        coordinator.ResetWorkflowState();
        Assert.Null(coordinator.CurrentPurchase);
    }

    [Fact]
    public async Task PurchaseWorkflowService_should_throw_without_session_before_calling_sales_api()
    {
        var api = new CountingSalesApiClient();
        var service = new PurchaseWorkflowService(api, new RecordingPrinter(), new DesktopClientOptions(), new SessionContext(), new InputValidator());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculatePurchaseAsync(
            "POS-01",
            "+79990001122",
            100m,
            null,
            0m,
            new[] { new PurchaseItemInput(1, 1m, 100m, 10) },
            CancellationToken.None));

        Assert.Equal(0, api.CalculateCalls);
    }

    [Fact]
    public async Task PurchaseWorkflowService_should_print_all_returned_coupons_after_confirmation()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("jwt", DateTime.UtcNow.AddHours(1), "Cashier", "cashier"));
        var printer = new RecordingPrinter();
        var service = new PurchaseWorkflowService(new MultiCouponSalesApi(), printer, new DesktopClientOptions { WorkstationCode = "WS-99" }, session, new InputValidator());

        var result = await service.ConfirmPurchaseAsync(123, CancellationToken.None);

        Assert.Equal("Confirmed", result.Status);
        Assert.Equal(new[] { "A100", "B200" }, printer.Printed.Select(x => x.CouponCode).ToArray());
    }

    [Fact]
    public async Task PurchaseWorkflowService_should_pass_explicit_workstation_to_confirm_and_rollback()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("jwt", DateTime.UtcNow.AddHours(1), "Cashier", "cashier"));
        var api = new CapturingSalesApi();
        var service = new PurchaseWorkflowService(api, new RecordingPrinter(), new DesktopClientOptions { WorkstationCode = "DEFAULT" }, session, new InputValidator());

        await service.ConfirmAsync(1, "WS-EXPLICIT", CancellationToken.None);
        await service.RollbackAsync(1, "WS-ROLLBACK", "Отмена", CancellationToken.None);

        Assert.Equal("WS-EXPLICIT", api.LastConfirmedWorkstation);
        Assert.Equal("WS-ROLLBACK", api.LastRollbackWorkstation);
        Assert.Equal("Отмена", api.LastRollbackReason);
    }

    [Fact]
    public async Task LoyaltySettingsService_should_block_cashier_from_manager_catalog()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("jwt", DateTime.UtcNow.AddHours(1), "Cashier", "cashier"));
        var service = new LoyaltySettingsService(new FakeOffersApiClient(), new FakeReferenceDataApiClient(), session, new RoleAccessService());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetCatalogAsync(CancellationToken.None));
    }

    [Fact]
    public async Task LoyaltySettingsService_should_route_create_update_and_delete_for_manager()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("jwt", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var offers = new RecordingOffersApiClient();
        var service = new LoyaltySettingsService(offers, new FakeReferenceDataApiClient(), session, new RoleAccessService());

        var created = await service.SaveOfferAsync(ValidOffer() with { Id = 0 }, CancellationToken.None);
        var updated = await service.SaveOfferAsync(ValidOffer() with { Id = created.Id, Name = "Обновлено" }, CancellationToken.None);
        await service.DeleteOfferAsync(updated.Id, CancellationToken.None);

        Assert.Equal(1, offers.CreateCalls);
        Assert.Equal(1, offers.UpdateCalls);
        Assert.Equal(new[] { updated.Id }, offers.ArchivedIds.ToArray());
    }

    [Fact]
    public async Task CustomerCardService_should_validate_before_customer_api_call()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("jwt", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var customers = new CountingCustomersApiClient();
        var service = new CustomerCardService(customers, new FakeOffersApiClient(), session, new InputValidator());

        await Assert.ThrowsAsync<DesktopApiException>(() => service.SearchByPhoneAsync("short", CancellationToken.None));

        Assert.Equal(0, customers.GetByPhoneCalls);
    }

    [Fact]
    public async Task ReportsService_should_require_active_session()
    {
        var service = new ReportsService(new FakeReportsApiClient(), new SessionContext());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.BuildBuyerActivityReportAsync(null, null, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportCsvAsync(null, null, CancellationToken.None));
    }

    private static PersonalOfferModel ValidOffer()
        => new(
            0,
            "Active",
            null,
            null,
            "Скидка",
            "Описание",
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(7),
            "Percent",
            10m,
            "Fixed",
            0m,
            "AllReceipt",
            null,
            null,
            0m);

    private sealed class RecordingPrinter : IReceiptPrinterAdapter
    {
        public List<CouponModel> Printed { get; } = new();

        public Task PrintCouponAsync(CouponModel coupon, CancellationToken cancellationToken)
        {
            Printed.Add(coupon);
            return Task.CompletedTask;
        }
    }

    private sealed class MultiCouponSalesApi : ISalesApiClient
    {
        public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
            => Task.FromResult(new EnsureWorkstationModel(workstationCode, $"queue.{workstationCode}", true));

        public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
            => Task.FromResult(new PurchaseLoyaltyResultModel(1, "Calculated", request.InitialAmount, 0m, 0m, 0m, null, null, Array.Empty<int>()));

        public Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
            => Task.FromResult(new WorkflowOperationModel(
                receiptId,
                "Confirmed",
                "ok",
                null,
                new[]
                {
                    new CouponModel("A100", "Первый", DateTime.UtcNow.AddDays(1)),
                    new CouponModel("B200", "Второй", DateTime.UtcNow.AddDays(2))
                }));

        public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
            => Task.FromResult(new WorkflowOperationModel(receiptId, "RolledBack", reason));

        public Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
            => Task.FromResult(new ReceiptStatusModel(receiptId, "Calculated", "POS", 100m, 100m, 0m, null, null, null));
    }

    private sealed class RecordingOffersApiClient : IOffersApiClient
    {
        public int CreateCalls { get; private set; }
        public int UpdateCalls { get; private set; }
        public List<int> ArchivedIds { get; } = new();

        public Task<IReadOnlyCollection<PersonalOfferModel>> GetActiveAsync(string phone, string token, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<PersonalOfferModel>>(Array.Empty<PersonalOfferModel>());

        public Task<IReadOnlyCollection<PersonalOfferModel>> GetCatalogAsync(string token, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<PersonalOfferModel>>(Array.Empty<PersonalOfferModel>());

        public Task<PersonalOfferModel> CreateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
        {
            CreateCalls++;
            return Task.FromResult(offer with { Id = 501 });
        }

        public Task<PersonalOfferModel> UpdateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
        {
            UpdateCalls++;
            return Task.FromResult(offer);
        }

        public Task ArchiveAsync(int id, string token, CancellationToken cancellationToken)
        {
            ArchivedIds.Add(id);
            return Task.CompletedTask;
        }
    }
}
