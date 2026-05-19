using System.Text.Json;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Messaging;
using CashDeskServer.Api.Services.Acquiring;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Logging.Abstractions;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/cash")]
public sealed class CashController : ControllerBase
{
    private static readonly string[] PaymentTypes = ["Cash", "Card", "GiftCertificate"];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ErpClient _erpClient;
    private readonly CashDeskSessionState _sessionState;
    private readonly ILocalCashDeskStorage _storage;
    private readonly WorkstationCodeProvider _workstationCodeProvider;
    private readonly IStripeAcquiringService _stripeAcquiringService;
    private readonly ICashOperationLogger _operationLogger;
    private readonly ILogger<CashController> _logger;

    public CashController(
        ErpClient erpClient,
        CashDeskSessionState sessionState,
        ILocalCashDeskStorage storage,
        WorkstationCodeProvider workstationCodeProvider,
        IStripeAcquiringService? stripeAcquiringService = null,
        ICashOperationLogger? operationLogger = null,
        ILogger<CashController>? logger = null)
    {
        _erpClient = erpClient;
        _sessionState = sessionState;
        _storage = storage;
        _workstationCodeProvider = workstationCodeProvider;
        _stripeAcquiringService = stripeAcquiringService ?? new DisabledStripeAcquiringService();
        _operationLogger = operationLogger ?? NoopCashOperationLogger.Instance;
        _logger = logger ?? NullLogger<CashController>.Instance;
    }

    [HttpPost("receipts/draft")]
    [HttpPost("receipts")]
    public async Task<IActionResult> CreateDraft(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateDraftReceiptRequest? request,
        CancellationToken cancellationToken)
    {
        request = new CreateDraftReceiptRequest(null, 0m);

        if (!_sessionState.IsCashierLoggedIn)
        {
            return Unauthorized(new { error = "Сначала нужно войти под кассиром" });
        }

        var workstationCode = GetWorkstationCode();
        if (string.IsNullOrWhiteSpace(workstationCode))
        {
            return BadRequest(new { error = "Сначала нужно проверить рабочее место" });
        }

        var shift = await _storage.GetCurrentShiftAsync(workstationCode, cancellationToken);
        if (shift is null)
        {
            return BadRequest(new { error = "Сначала нужно открыть смену" });
        }

        var receipt = await _storage.CreateDraftReceiptAsync(
            request,
            shift.ShiftId,
            _sessionState.CashierLogin,
            _sessionState.CashierName,
            workstationCode,
            cancellationToken);

        await _operationLogger.LogAsync(
            "ReceiptDraftCreated",
            "Создан черновик чека",
            receipt.ShiftId,
            receipt.LocalReceiptId,
            new { receipt.LocalReceiptId },
            cancellationToken);

        return Ok(new CreateDraftReceiptResponse(receipt.LocalReceiptId, receipt));
    }

    [HttpPost("receipts/{localReceiptId}/items")]
    public async Task<IActionResult> AddItem(
        [FromRoute] string localReceiptId,
        [FromBody] AddReceiptItemRequest request,
        CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        if (request.Quantity <= 0)
        {
            return BadRequest(new { error = "Количество товара должно быть больше нуля" });
        }

        try
        {
            var product = await _erpClient.GetProductByIdAsync(
                request.ProductId,
                _sessionState.CashierToken!,
                cancellationToken);

            if (product is null)
            {
                return NotFound(new { error = "Товар не найден в ERP" });
            }

            var receipt = await _storage.AddDraftItemAsync(
                localReceiptId,
                product,
                request.Quantity,
                cancellationToken);

            await _operationLogger.LogAsync(
                "ReceiptItemAdded",
                "Товар добавлен в чек",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new { request.ProductId, request.Quantity },
                cancellationToken);

            return Ok(receipt);
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = "Не получилось получить товар из ERP" });
        }
        catch (InvalidOperationException ex) when (ex.Message == "Чек не найден")
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("products/by-barcode/{barcode}")]
    public async Task<IActionResult> GetProductByBarcode(
        [FromRoute] string barcode,
        CancellationToken cancellationToken)
    {
        if (!_sessionState.IsCashierLoggedIn)
        {
            return Unauthorized(new { error = "Сначала войдите под кассиром" });
        }

        if (string.IsNullOrWhiteSpace(barcode))
        {
            return BadRequest(new { error = "Штрихкод не указан" });
        }

        try
        {
            var product = await _erpClient.GetProductByBarcodeAsync(
                barcode.Trim(),
                _sessionState.CashierToken!,
                cancellationToken);

            if (product is null)
            {
                return NotFound(new { error = $"Товар со штрихкодом {barcode.Trim()} не найден" });
            }

            return Ok(product);
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = "Не удалось получить товар из ERP" });
        }
    }

    [HttpPost("receipts/{localReceiptId}/items/by-barcode")]
    public async Task<IActionResult> AddItemByBarcode(
        [FromRoute] string localReceiptId,
        [FromBody] AddReceiptItemByBarcodeRequest request,
        CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        if (string.IsNullOrWhiteSpace(request.Barcode))
        {
            return BadRequest(new { error = "Штрихкод не указан" });
        }

        if (request.Quantity <= 0)
        {
            return BadRequest(new { error = "Количество товара должно быть больше нуля" });
        }

        try
        {
            var product = await _erpClient.GetProductByBarcodeAsync(
                request.Barcode.Trim(),
                _sessionState.CashierToken!,
                cancellationToken);

            if (product is null)
            {
                return NotFound(new { error = "Товар по штрихкоду не найден в ERP" });
            }

            var receipt = await _storage.AddDraftItemAsync(
                localReceiptId,
                product,
                request.Quantity,
                cancellationToken);

            await _operationLogger.LogAsync(
                "ReceiptItemAdded",
                "Товар добавлен в чек",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new { request.Barcode, request.Quantity },
                cancellationToken);

            return Ok(receipt);
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = "Не получилось получить товар из ERP" });
        }
        catch (InvalidOperationException ex) when (ex.Message == "Чек не найден")
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPut("receipts/{localReceiptId}/items/{productId:int}")]
    public async Task<IActionResult> UpdateItemQuantity(
        [FromRoute] string localReceiptId,
        [FromRoute] int productId,
        [FromBody] UpdateReceiptItemQuantityRequest request,
        CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        if (request.Quantity <= 0)
        {
            return BadRequest(new { error = "Количество товара должно быть больше нуля" });
        }

        try
        {
            var receipt = await _storage.UpdateDraftItemQuantityAsync(
                localReceiptId,
                productId,
                request.Quantity,
                cancellationToken);

            await _operationLogger.LogAsync(
                "ReceiptItemUpdated",
                "Количество товара изменено",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new { productId, request.Quantity },
                cancellationToken);

            return Ok(receipt);
        }
        catch (InvalidOperationException ex) when (ex.Message == "Чек не найден")
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpDelete("receipts/{localReceiptId}/items/{productId:int}")]
    public async Task<IActionResult> DeleteItem(
        [FromRoute] string localReceiptId,
        [FromRoute] int productId,
        CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        try
        {
            var receipt = await _storage.DeleteDraftItemAsync(localReceiptId, productId, cancellationToken);
            await _operationLogger.LogAsync(
                "ReceiptItemDeleted",
                "Товар удалён из чека",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new { productId },
                cancellationToken);

            return Ok(receipt);
        }
        catch (InvalidOperationException ex) when (ex.Message == "Чек не найден")
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("receipts/{localReceiptId}/calculate")]
    public async Task<IActionResult> CalculateDraft(
        [FromRoute] string localReceiptId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CalculateDraftReceiptRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        return await SendDraftToErpInternalAsync(localReceiptId, cancellationToken);
    }

    [HttpPost("receipts/{localReceiptId}/send-to-erp")]
    public Task<IActionResult> SendDraftToErp(
        [FromRoute] string localReceiptId,
        CancellationToken cancellationToken)
    {
        return SendDraftToErpInternalAsync(localReceiptId, cancellationToken);
    }

    private async Task<IActionResult> SendDraftToErpInternalAsync(
        string localReceiptId,
        CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        if (receipt.Status != "Draft")
        {
            return BadRequest(new { error = "Рассчитать можно только черновик чека" });
        }

        if (receipt.Items.Count == 0)
        {
            return BadRequest(new { error = "В чеке нет товаров" });
        }

        var erpItems = MergeItemsForErp(receipt.Items);
        var erpInitialAmount = erpItems.Sum(x => x.LineTotal);
        var correlationId = $"cashdesk-{receipt.LocalReceiptId}-{Guid.NewGuid():N}";

        var payload = new ErpSubmitReceiptRequest(
            "POS",
            erpInitialAmount,
            GetWorkstationCode(),
            correlationId,
            erpItems,
            receipt.LocalReceiptId,
            _sessionState.CashierLogin,
            _sessionState.CashierName,
            receipt.ShiftId);

        try
        {
            var waitingReceipt = await _storage.MarkReceiptWaitingForLoyaltyAsync(
                localReceiptId,
                correlationId,
                cancellationToken);

            _logger.LogInformation(
                "Отправляем чек в ERP: localReceiptId={LocalReceiptId}, correlationId={CorrelationId}, itemsCount={ItemsCount}, initialAmount={InitialAmount}, endpoint={Endpoint}",
                receipt.LocalReceiptId,
                correlationId,
                erpItems.Count,
                erpInitialAmount,
                "/api/sales/cashdesk/submit");

            var erpResult = await _erpClient.SubmitReceiptForLoyaltyAsync(payload, _sessionState.CashierToken!, cancellationToken);
            if (erpResult.ReceiptId > 0)
            {
                waitingReceipt = await _storage.MarkReceiptWaitingForLoyaltyAsync(
                    localReceiptId,
                    correlationId,
                    cancellationToken,
                    erpResult.ReceiptId);

                _logger.LogInformation(
                    "Локальный чек связан с ERP: localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, correlationId={CorrelationId}",
                    waitingReceipt.LocalReceiptId,
                    waitingReceipt.ErpReceiptId,
                    waitingReceipt.CorrelationId);
            }

            if (!IsAcceptedErpSubmitStatus(erpResult.Status))
            {
                await _storage.MarkReceiptFailedAsync(
                    localReceiptId,
                    $"ERP вернула статус {erpResult.Status}",
                    cancellationToken);

                return BadRequest(new
                {
                    error = "Не получилось рассчитать чек через ERP",
                    details = $"ERP вернула статус {erpResult.Status}"
                });
            }

            await _operationLogger.LogAsync(
                "ReceiptCalculated",
                "Чек отправлен в ERP, ждём обработку лояльности",
                waitingReceipt.ShiftId,
                waitingReceipt.LocalReceiptId,
                new { waitingReceipt.ErpReceiptId, waitingReceipt.InitialAmount, correlationId, erpResult.Status },
                cancellationToken);

            _logger.LogInformation(
                "Чек отправлен в ERP: localReceiptId={LocalReceiptId}, correlationId={CorrelationId}, erpReceiptId={ErpReceiptId}, erpStatus={ErpStatus}, localStatus={LocalStatus}",
                waitingReceipt.LocalReceiptId,
                correlationId,
                waitingReceipt.ErpReceiptId,
                erpResult.Status,
                waitingReceipt.Status);

            return Ok(new SendReceiptToErpResponse(
                waitingReceipt.LocalReceiptId,
                waitingReceipt.ErpReceiptId,
                waitingReceipt.CorrelationId,
                waitingReceipt.Status,
                "Чек отправлен в ERP, ждём обработку лояльности",
                waitingReceipt));
        }
        catch (ExternalApiException ex)
        {
            await _storage.MarkReceiptFailedAsync(
                localReceiptId,
                ex.Details ?? ex.Message,
                cancellationToken);

            return StatusCode(ex.StatusCode, new
            {
                error = "Не удалось отправить чек в ERP",
                details = ex.Details ?? ex.Message
            });
        }
        catch (InvalidOperationException ex) when (ex.Message == "Чек не найден")
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    private static bool IsAcceptedErpSubmitStatus(string? status)
    {
        return status is "WaitingForLoyalty" or "CalculationRequested" or "SentToErp";
    }

    private static bool IsReadyReceiptStatus(string? status)
    {
        return status is "Calculated" or "LoyaltyCalculated" or "Ready" or "ReadyForPayment" or "Failed" or "LoyaltyFailed" or "Error";
    }

    [NonAction]
    public Task<IActionResult> CalculateDraft(
        string localReceiptId,
        CancellationToken cancellationToken)
    {
        return CalculateDraft(localReceiptId, null, cancellationToken);
    }

    [HttpPost("calculate")]
    public async Task<IActionResult> Calculate([FromBody] CashCalculateRequest request, CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        if (request.Items is null || request.Items.Count == 0)
        {
            return BadRequest(new { error = "В чеке должен быть хотя бы один товар" });
        }

        if (request.Items.Any(x => x.Quantity <= 0 || x.Price <= 0))
        {
            return BadRequest(new { error = "Количество и цена товара должны быть больше нуля" });
        }

        if (request.InitialAmount <= 0)
        {
            return BadRequest(new { error = "Сумма чека должна быть больше нуля" });
        }

        var erpItems = MergeItemsForErp(request.Items);
        var erpInitialAmount = erpItems.Sum(x => x.LineTotal);
        var correlationId = $"cashdesk-legacy-{Guid.NewGuid():N}";

        var payload = new ErpCalculateReceiptRequest(
            request.DeviceCode,
            null,
            erpInitialAmount,
            null,
            0m,
            GetWorkstationCode(),
            erpItems,
            correlationId);

        try
        {
            var erpResult = await _erpClient.CalculateAsync(payload, _sessionState.CashierToken!, cancellationToken);
            if (!string.Equals(erpResult.Status, "Calculated", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { error = "ERP не смог рассчитать чек", details = $"ERP вернула статус {erpResult.Status}" });
            }

            var receipt = await _storage.SaveCalculatedReceiptAsync(
                request with
                {
                    CustomerPhone = null,
                    CouponCode = null,
                    RequestedBonuses = 0m,
                    InitialAmount = erpInitialAmount,
                    Items = erpItems
                },
                erpResult,
                readinessError.ShiftId!,
                _sessionState.CashierLogin,
                _sessionState.CashierName,
                GetWorkstationCode(),
                cancellationToken);

            await _operationLogger.LogAsync(
                "ReceiptCalculated",
                "Чек рассчитан через ERP",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new { receipt.ErpReceiptId, receipt.FinalAmount },
                cancellationToken);

            return Ok(new CalculateReceiptResponse(receipt, erpResult));
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message, details = ex.Details });
        }
    }

    [HttpPost("receipts/{localReceiptId}/payments/card/create")]
    public async Task<IActionResult> CreateCardPayment(
        [FromRoute] string localReceiptId,
        [FromBody] CreateCardPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        if (request.Amount <= 0)
        {
            return BadRequest(new { error = "Сумма оплаты должна быть больше нуля" });
        }

        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        if (receipt.Status == "Paid")
        {
            return BadRequest(new { error = "Чек уже оплачен" });
        }

        if (receipt.Status != "ReadyForPayment" && receipt.Status != "PartiallyPaid")
        {
            return BadRequest(new { error = "Чек ещё не готов к оплате" });
        }

        var remainingAmount = receipt.FinalAmount - receipt.PaidAmount;
        if (remainingAmount <= 0)
        {
            return BadRequest(new { error = "Чек уже оплачен" });
        }

        if (request.Amount > remainingAmount)
        {
            return BadRequest(new { error = "Картой нельзя оплатить больше остатка по чеку" });
        }

        try
        {
            var externalPayment = await _stripeAcquiringService.CreateCheckoutSessionAsync(
                receipt,
                request.Amount,
                cancellationToken);

            var savedPayment = await _storage.AddExternalPaymentAsync(
                receipt.LocalReceiptId,
                externalPayment.Provider,
                externalPayment.ProviderSessionId,
                externalPayment.ProviderPaymentIntentId,
                externalPayment.Status,
                externalPayment.Amount,
                externalPayment.Currency,
                externalPayment.CheckoutUrl,
                externalPayment.ErrorMessage,
                cancellationToken);

            await _operationLogger.LogAsync(
                "PaymentAccepted",
                "Создан платёж картой через эквайринг",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new
                {
                    savedPayment.Provider,
                    savedPayment.ProviderPaymentId,
                    savedPayment.Amount,
                    savedPayment.Status
                },
                cancellationToken);

            return Ok(new CreateCardPaymentResponse(
                savedPayment.ProviderPaymentId,
                savedPayment.Provider,
                savedPayment.ProviderPaymentId,
                savedPayment.Status,
                savedPayment.Amount,
                savedPayment.Currency,
                savedPayment.ConfirmationUrl ?? string.Empty));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                ex,
                "Не удалось создать платёж Stripe: localReceiptId={LocalReceiptId}, amount={Amount}",
                localReceiptId,
                request.Amount);
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Не удалось создать платёж Stripe" });
        }
    }

    [HttpGet("payments/{paymentId}/status")]
    public async Task<IActionResult> GetCardPaymentStatus(
        [FromRoute] string paymentId,
        CancellationToken cancellationToken)
    {
        if (!_sessionState.IsCashierLoggedIn)
        {
            return Unauthorized(new { error = "Сначала нужно войти под кассиром" });
        }

        var externalPayment = await _storage.GetExternalPaymentAsync(paymentId, cancellationToken);
        if (externalPayment is null)
        {
            return NotFound(new { error = "Платёж не найден" });
        }

        try
        {
            var status = await _stripeAcquiringService.GetCheckoutSessionStatusAsync(
                externalPayment.ProviderPaymentId,
                cancellationToken);

            var updatedPayment = await _storage.UpdateExternalPaymentStatusAsync(
                externalPayment.ProviderPaymentId,
                status.ProviderPaymentIntentId,
                status.Status,
                status.PaidAt,
                status.ErrorMessage,
                cancellationToken);

            var receipt = await _storage.GetReceiptAsync(updatedPayment.LocalReceiptId, null, cancellationToken);
            if (receipt is null)
            {
                return NotFound(new { error = "Чек не найден" });
            }

            if (status.Status == "Succeeded")
            {
                if (!receipt.Payments.Any(x =>
                        string.Equals(x.ExternalProvider, updatedPayment.Provider, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(x.ExternalPaymentId, updatedPayment.ProviderPaymentId, StringComparison.OrdinalIgnoreCase)))
                {
                    receipt = await _storage.UpdateReceiptPaymentAsync(
                        receipt.LocalReceiptId,
                        "Card",
                        updatedPayment.Amount,
                        null,
                        null,
                        null,
                        null,
                        updatedPayment.Provider,
                        updatedPayment.ProviderPaymentId,
                        cancellationToken);

                    await _operationLogger.LogAsync(
                        "PaymentAccepted",
                        "Оплата картой прошла успешно",
                        receipt.ShiftId,
                        receipt.LocalReceiptId,
                        new
                        {
                            updatedPayment.Provider,
                            updatedPayment.ProviderPaymentId,
                            updatedPayment.Amount
                        },
                        cancellationToken);
                }

                return Ok(new CardPaymentStatusResponse(
                    updatedPayment.ProviderPaymentId,
                    updatedPayment.Provider,
                    updatedPayment.Status,
                    true,
                    "Оплата картой прошла успешно",
                    receipt));
            }

            if (status.Status == "Canceled")
            {
                return Ok(new CardPaymentStatusResponse(
                    updatedPayment.ProviderPaymentId,
                    updatedPayment.Provider,
                    updatedPayment.Status,
                    false,
                    status.ErrorMessage ?? "Платёж отменён",
                    receipt));
            }

            if (status.Status == "Failed")
            {
                return Ok(new CardPaymentStatusResponse(
                    updatedPayment.ProviderPaymentId,
                    updatedPayment.Provider,
                    updatedPayment.Status,
                    false,
                    status.ErrorMessage ?? "Не удалось проверить платёж",
                    receipt));
            }

            return Ok(new CardPaymentStatusResponse(
                updatedPayment.ProviderPaymentId,
                updatedPayment.Provider,
                updatedPayment.Status,
                false,
                "Платёж пока не завершён",
                receipt));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                ex,
                "Не удалось проверить платёж Stripe: paymentId={PaymentId}",
                paymentId);
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Не удалось проверить платёж Stripe" });
        }
    }

    [HttpPost("pay")]
    public async Task<IActionResult> Pay([FromBody] PayReceiptRequest request, CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        if (string.IsNullOrWhiteSpace(request.LocalReceiptId))
        {
            return BadRequest(new { error = "Чек не найден" });
        }

        var paymentType = NormalizePaymentType(request.PaymentType);
        if (paymentType is null)
        {
            return BadRequest(new { error = "Неподдерживаемый тип оплаты" });
        }

        if (paymentType == "Card")
        {
            return BadRequest(new { error = "Для оплаты картой создайте платёж через эквайринг" });
        }

        var certificateCode = string.IsNullOrWhiteSpace(request.CertificateCode)
            ? null
            : request.CertificateCode.Trim();
        if (paymentType == "GiftCertificate" && string.IsNullOrWhiteSpace(certificateCode))
        {
            return BadRequest(new { error = "Введите код сертификата" });
        }

        try
        {
            var currentReceipt = await _storage.GetReceiptAsync(request.LocalReceiptId, null, cancellationToken);
            if (currentReceipt is null)
            {
                return NotFound(new { error = "Чек не найден" });
            }

            if (currentReceipt.Status == "Paid")
            {
                return BadRequest(new { error = "Чек уже оплачен" });
            }

            if (currentReceipt.Status != "ReadyForPayment" && currentReceipt.Status != "PartiallyPaid")
            {
                return BadRequest(new { error = "Чек ещё не готов к оплате" });
            }

            if (request.Amount <= 0)
            {
                return BadRequest(new { error = paymentType == "Cash"
                    ? "Введите сумму, которую дал покупатель"
                    : "Сумма оплаты должна быть больше нуля" });
            }

            var remainingBeforePayment = currentReceipt.FinalAmount - currentReceipt.PaidAmount;
            if (remainingBeforePayment <= 0)
            {
                return BadRequest(new { error = "Чек уже оплачен" });
            }

            var creditedAmount = request.Amount;
            decimal receivedAmount = request.Amount;
            decimal changeAmount = 0m;
            decimal burnedAmount = 0m;

            if (paymentType == "Cash")
            {
                creditedAmount = Math.Min(request.Amount, remainingBeforePayment);
                changeAmount = request.Amount > remainingBeforePayment
                    ? request.Amount - remainingBeforePayment
                    : 0m;
            }
            else if (paymentType == "Card" && request.Amount > remainingBeforePayment)
            {
                return BadRequest(new { error = "Картой нельзя оплатить больше остатка по чеку" });
            }

            if (paymentType == "GiftCertificate")
            {
                var validation = await _erpClient.ValidateGiftCertificateAsync(
                    new ValidateGiftCertificateRequest(certificateCode!, remainingBeforePayment),
                    _sessionState.CashierToken!,
                    cancellationToken);

                _logger.LogInformation(
                    "Сертификат проверен: localReceiptId={LocalReceiptId}, certificateCode={CertificateCode}, amount={Amount}, balance={Balance}, status={Status}",
                    request.LocalReceiptId,
                    validation.Code,
                    remainingBeforePayment,
                    validation.Balance,
                    validation.Status);

                if (!validation.IsValid)
                {
                    return BadRequest(new { error = validation.Message });
                }

                creditedAmount = validation.CreditedAmount > 0
                    ? validation.CreditedAmount
                    : Math.Min(validation.Balance, remainingBeforePayment);
                burnedAmount = validation.WillBurnAmount > 0
                    ? validation.WillBurnAmount
                    : Math.Max(0m, validation.Balance - creditedAmount);
                receivedAmount = validation.Balance;

                if (creditedAmount <= 0)
                {
                    return BadRequest(new { error = "Сертификат уже использован" });
                }
            }

            var receipt = await _storage.UpdateReceiptPaymentAsync(
                request.LocalReceiptId,
                paymentType,
                creditedAmount,
                certificateCode,
                paymentType == "Cash" ? receivedAmount : null,
                paymentType == "Cash" ? changeAmount : null,
                paymentType == "GiftCertificate" ? burnedAmount : null,
                cancellationToken);

            if (paymentType == "GiftCertificate")
            {
                _logger.LogInformation(
                    "Сертификат применён к оплате: localReceiptId={LocalReceiptId}, certificateCode={CertificateCode}, creditedAmount={CreditedAmount}, burnedAmount={BurnedAmount}",
                    receipt.LocalReceiptId,
                    certificateCode,
                    creditedAmount,
                    burnedAmount);
            }

            await _operationLogger.LogAsync(
                "PaymentAccepted",
                "Оплата принята",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new
                {
                    paymentType,
                    requestedAmount = request.Amount,
                    creditedAmount,
                    receivedAmount,
                    changeAmount,
                    certificateCode,
                    burnedAmount
                },
                cancellationToken);

            var remainingAfterPayment = Math.Max(0m, receipt.FinalAmount - receipt.PaidAmount);

            return Ok(new PayReceiptResponse(
                receipt,
                GetPaymentMessage(paymentType),
                creditedAmount,
                receivedAmount,
                changeAmount,
                remainingAfterPayment,
                burnedAmount));
        }
        catch (InvalidOperationException ex) when (ex.Message == "Чек не найден")
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message, details = ex.Details });
        }
    }

    [HttpPost("receipts/{localReceiptId}/pay")]
    public Task<IActionResult> PayReceiptByRoute(
        [FromRoute] string localReceiptId,
        [FromBody] PayReceiptRequest request,
        CancellationToken cancellationToken)
    {
        return Pay(request with { LocalReceiptId = localReceiptId }, cancellationToken);
    }

    [HttpGet("receipts/current-shift")]
    public async Task<IActionResult> GetCurrentShiftReceipts(CancellationToken cancellationToken)
    {
        if (!_sessionState.IsCashierLoggedIn)
        {
            return Unauthorized(new { error = "Сначала войдите под кассиром" });
        }

        try
        {
            return Ok(await _storage.GetShiftReceiptsAsync(GetWorkstationCode(), cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpGet("receipts/{localReceiptId}")]
    public async Task<IActionResult> GetReceipt([FromRoute] string localReceiptId, CancellationToken cancellationToken)
    {
        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        receipt = await TryRefreshReceiptFromErpAsync(receipt, cancellationToken);
        return Ok(receipt);
    }

    [HttpGet("receipts/{localReceiptId}/payments")]
    public async Task<IActionResult> GetReceiptPayments(
        [FromRoute] string localReceiptId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _storage.GetReceiptPaymentsAsync(localReceiptId, cancellationToken));
        }
        catch (InvalidOperationException ex) when (ex.Message == "Чек не найден")
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpPost("receipts/{localReceiptId}/cancel")]
    public async Task<IActionResult> CancelReceipt(
        [FromRoute] string localReceiptId,
        CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        if (receipt.Status == "PartiallyPaid")
        {
            return BadRequest(new { error = "Чек уже частично оплачен. Сначала выполните возврат оплаты." });
        }

        if (receipt.Status is "Paid" or "Confirmed" or "Fiscalized")
        {
            return BadRequest(new { error = "Этот чек уже завершён, отменить его нельзя" });
        }

        if (receipt.Status == "ReadyForPayment" && receipt.ErpReceiptId > 0)
        {
            var payload = new ErpRollbackReceiptRequest(
                receipt.ErpReceiptId,
                GetWorkstationCode(),
                "Отмена чека со стороны кассы",
                receipt.CorrelationId);

            try
            {
                await _erpClient.RollbackAsync(payload, _sessionState.CashierToken!, cancellationToken);
            }
            catch (ExternalApiException ex)
            {
                return StatusCode(ex.StatusCode, new
                {
                    error = "Не получилось отменить чек через ERP",
                    details = ex.Details ?? ex.Message
                });
            }
        }

        try
        {
            var cancelledReceipt = await _storage.CancelReceiptAsync(localReceiptId, cancellationToken);
            await _operationLogger.LogAsync(
                "ReceiptRolledBack",
                "Чек отменён",
                cancelledReceipt.ShiftId,
                cancelledReceipt.LocalReceiptId,
                new { cancelledReceipt.ErpReceiptId, cancelledReceipt.Status },
                cancellationToken);

            return Ok(new CancelReceiptResponse(cancelledReceipt, "Чек отменён"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("receipts/{localReceiptId}/cancel-payment")]
    public Task<IActionResult> CancelPayment(
        [FromRoute] string localReceiptId,
        CancellationToken cancellationToken)
    {
        return CancelReceipt(localReceiptId, cancellationToken);
    }

    [HttpPost("confirm-paid")]
    public async Task<IActionResult> ConfirmPaid([FromBody] ConfirmPaidRequest request, CancellationToken cancellationToken)
    {
        return await ConfirmPaidInternalAsync(request.LocalReceiptId, cancellationToken);
    }

    [HttpPost("confirm")]
    public async Task<IActionResult> Confirm([FromBody] ConfirmReceiptRequest request, CancellationToken cancellationToken)
    {
        var receipt = await _storage.GetReceiptAsync(request.LocalReceiptId, request.ReceiptId, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        return await ConfirmPaidInternalAsync(receipt.LocalReceiptId, cancellationToken);
    }

    [HttpPost("receipts/{localReceiptId}/confirm")]
    public Task<IActionResult> ConfirmByRoute(
        [FromRoute] string localReceiptId,
        CancellationToken cancellationToken)
    {
        return ConfirmPaidInternalAsync(localReceiptId, cancellationToken);
    }

    [HttpPost("rollback")]
    public async Task<IActionResult> Rollback([FromBody] RollbackWorkflowRequest request, CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        var receipt = await _storage.GetReceiptAsync(request.LocalReceiptId, request.ReceiptId, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        if (receipt.Status == "Confirmed" || receipt.Status == "Fiscalized")
        {
            return BadRequest(new { error = "Покупка уже подтверждена" });
        }

        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? "Откат со стороны кассы"
            : request.Reason.Trim();

        var payload = new ErpRollbackReceiptRequest(
            receipt.ErpReceiptId,
            GetWorkstationCode(),
            reason,
            receipt.CorrelationId);

        try
        {
            var erpResult = await _erpClient.RollbackAsync(payload, _sessionState.CashierToken!, cancellationToken);
            var rolledBackReceipt = await _storage.MarkReceiptRolledBackAsync(receipt.LocalReceiptId, cancellationToken);
            await _operationLogger.LogAsync(
                "ReceiptRolledBack",
                "Чек откатан",
                rolledBackReceipt.ShiftId,
                rolledBackReceipt.LocalReceiptId,
                new { rolledBackReceipt.ErpReceiptId, reason },
                cancellationToken);

            return Ok(new RollbackReceiptResponse(rolledBackReceipt, erpResult));
        }
        catch (ExternalApiException ex) when (IsErpUnavailable(ex))
        {
            var pendingReceipt = await SavePendingSyncAsync(
                receipt.LocalReceiptId,
                "RollbackReceipt",
                payload,
                ex.Message,
                cancellationToken);

            return StatusCode(StatusCodes.Status202Accepted, new
            {
                message = "Откат сохранён локально, но ERP сейчас недоступна. Операция будет отправлена позже.",
                receipt = pendingReceipt
            });
        }
        catch (ExternalApiException ex)
        {
            _logger.LogWarning(
                ex,
                "ERP отклонила подтверждение оплаты: endpoint={Endpoint}, statusCode={StatusCode}, details={Details}, localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, correlationId={CorrelationId}",
                "/api/sales/confirm",
                ex.StatusCode,
                ex.Details ?? ex.Message,
                receipt.LocalReceiptId,
                receipt.ErpReceiptId,
                receipt.CorrelationId);

            return StatusCode(ex.StatusCode, new
            {
                error = "Не удалось отправить подтверждение оплаты в ERP",
                details = ex.Details ?? ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    private async Task<IActionResult> ConfirmPaidInternalAsync(string localReceiptId, CancellationToken cancellationToken)
    {
        var readinessError = await CheckCashReadinessAsync(cancellationToken);
        if (readinessError.Result is not null)
        {
            return readinessError.Result;
        }

        if (string.IsNullOrWhiteSpace(localReceiptId))
        {
            return BadRequest(new { error = "Чек не найден" });
        }

        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        if (receipt.Status == "Confirmed" || receipt.Status == "Fiscalized")
        {
            return BadRequest(new { error = "Покупка уже подтверждена" });
        }

        if (receipt.Status == "Failed")
        {
            return BadRequest(new { error = "Чек в ошибочном статусе, оплату подтвердить нельзя" });
        }

        if (receipt.Status is "Draft" or "SentToErp" or "WaitingForLoyalty" or "Cancelled" or "RolledBack")
        {
            return BadRequest(new { error = "Чек ещё не готов к подтверждению оплаты" });
        }

        if (receipt.Status != "Paid" && receipt.Status != "SyncPending" && receipt.Status != "SyncFailed")
        {
            return BadRequest(new { error = "Сначала оплатите чек" });
        }

        if (receipt.ErpReceiptId <= 0)
        {
            return BadRequest(new { error = "У чека нет ERP ID, нельзя подтвердить оплату" });
        }

        var paidAt = receipt.Payments
            .OrderByDescending(x => x.PaidAt)
            .FirstOrDefault()
            ?.PaidAt;
        var payments = receipt.Payments
            .OrderBy(x => x.PaidAt)
            .ThenBy(x => x.Id)
            .Select(x => new ErpReceiptPaymentRequest(
                x.PaymentType,
                x.Amount,
                x.PaidAt,
                x.CertificateCode))
            .ToList();

        var payload = new ErpReceiptWorkflowRequest(
            receipt.ErpReceiptId,
            GetWorkstationCode(),
            receipt.CorrelationId,
            receipt.LocalReceiptId,
            receipt.PaymentType,
            receipt.PaidAmount,
            receipt.FinalAmount,
            paidAt ?? DateTime.UtcNow,
            receipt.CashierLogin,
            receipt.CashierName,
            payments);

        try
        {
            _logger.LogInformation(
                "Отправляем подтверждение оплаты в ERP: endpoint={Endpoint}, localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, correlationId={CorrelationId}, workstationCode={WorkstationCode}, paymentType={PaymentType}, paidAmount={PaidAmount}, finalAmount={FinalAmount}",
                "/api/sales/confirm",
                receipt.LocalReceiptId,
                receipt.ErpReceiptId,
                receipt.CorrelationId,
                GetWorkstationCode(),
                receipt.PaymentType,
                receipt.PaidAmount,
                receipt.FinalAmount);

            var erpResult = await _erpClient.ConfirmAsync(payload, _sessionState.CashierToken!, cancellationToken);
            if (!string.Equals(erpResult.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { error = "ERP не подтвердил покупку" });
            }

            var confirmedReceipt = await _storage.MarkReceiptConfirmedAsync(receipt.LocalReceiptId, cancellationToken);
            await _operationLogger.LogAsync(
                "ReceiptConfirmed",
                "Покупка подтверждена",
                confirmedReceipt.ShiftId,
                confirmedReceipt.LocalReceiptId,
                new { confirmedReceipt.ErpReceiptId, confirmedReceipt.FinalAmount },
                cancellationToken);

            return Ok(new ConfirmReceiptResponse(confirmedReceipt, erpResult));
        }
        catch (ExternalApiException ex) when (IsErpUnavailable(ex))
        {
            _logger.LogWarning(
                ex,
                "Не удалось отправить подтверждение оплаты в ERP: endpoint={Endpoint}, statusCode={StatusCode}, details={Details}, localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, correlationId={CorrelationId}",
                "/api/sales/confirm",
                ex.StatusCode,
                ex.Details ?? ex.Message,
                receipt.LocalReceiptId,
                receipt.ErpReceiptId,
                receipt.CorrelationId);

            var pendingReceipt = await SavePendingSyncAsync(
                receipt.LocalReceiptId,
                "ConfirmReceipt",
                payload,
                ex.Details ?? ex.Message,
                cancellationToken);

            return StatusCode(StatusCodes.Status202Accepted, new
            {
                message = "Не удалось отправить подтверждение оплаты в ERP. Чек сохранён локально и будет отправлен позже.",
                receipt = pendingReceipt
            });
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    private async Task<(IActionResult? Result, string? ShiftId)> CheckCashReadinessAsync(CancellationToken cancellationToken)
    {
        if (!_sessionState.IsCashierLoggedIn)
        {
            return (Unauthorized(new { error = "Сначала войдите под кассиром" }), null);
        }

        var workstationCode = GetWorkstationCode();
        if (string.IsNullOrWhiteSpace(workstationCode))
        {
            return (BadRequest(new { error = "Рабочее место кассы ещё не привязано" }), null);
        }

        var shift = await _storage.GetCurrentShiftAsync(workstationCode, cancellationToken);
        if (shift is null)
        {
            return (BadRequest(new { error = "Сначала откройте смену" }), null);
        }

        return (null, shift.ShiftId);
    }

    private async Task<LocalReceipt> TryRefreshReceiptFromErpAsync(LocalReceipt receipt, CancellationToken cancellationToken)
    {
        if (receipt.Status is not ("SentToErp" or "WaitingForLoyalty")
            || receipt.ErpReceiptId <= 0
            || !_sessionState.IsCashierLoggedIn
            || string.IsNullOrWhiteSpace(_sessionState.CashierToken))
        {
            return receipt;
        }

        try
        {
            _logger.LogInformation(
                "Проверяем статус чека в ERP для локального GET: localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, localStatus={Status}",
                receipt.LocalReceiptId,
                receipt.ErpReceiptId,
                receipt.Status);

            var erpReceipt = await _erpClient.GetReceiptStatusAsync(
                receipt.ErpReceiptId,
                _sessionState.CashierToken!,
                cancellationToken);
            if (erpReceipt is null || !IsReadyReceiptStatus(erpReceipt.Status))
            {
                _logger.LogInformation(
                    "ERP пока не вернула финальный статус чека: localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, erpStatus={ErpStatus}",
                    receipt.LocalReceiptId,
                    receipt.ErpReceiptId,
                    erpReceipt?.Status ?? "-");
                return receipt;
            }

            var receiptEvent = new ErpReceiptUpdatedEvent(
                $"poll-{erpReceipt.Id}-{erpReceipt.Status}-{erpReceipt.UpdatedAt.Ticks}",
                receipt.CorrelationId ?? string.Empty,
                erpReceipt.Id,
                receipt.WorkstationCode,
                erpReceipt.Status,
                erpReceipt.UpdatedAt == default ? DateTime.UtcNow : erpReceipt.UpdatedAt,
                erpReceipt.InitialAmount,
                erpReceipt.FinalAmount,
                0m,
                0m,
                Math.Max(0m, erpReceipt.InitialAmount - erpReceipt.FinalAmount),
                TryDeserialize<TerminalInfoDto>(erpReceipt.TerminalInfoJson),
                TryDeserialize<CouponPrintDto>(erpReceipt.CouponPrintJson),
                Array.Empty<int>(),
                null);

            var updated = await _storage.ApplyReceiptUpdatedEventAsync(receiptEvent, cancellationToken);
            if (updated is not null)
            {
                _logger.LogInformation(
                    "Чек обновлён через polling ERP: localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, status={Status}",
                    updated.LocalReceiptId,
                    updated.ErpReceiptId,
                    updated.Status);
                return updated;
            }
        }
        catch (ExternalApiException ex)
        {
            _logger.LogWarning(
                ex,
                "Не удалось получить обновлённый чек из ERP: localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}",
                receipt.LocalReceiptId,
                receipt.ErpReceiptId);
        }

        return receipt;
    }

    private static T? TryDeserialize<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private async Task<LocalReceipt> SavePendingSyncAsync(
        string localReceiptId,
        string operationType,
        object payload,
        string lastError,
        CancellationToken cancellationToken)
    {
        var pendingReceipt = await _storage.MarkReceiptSyncPendingAsync(localReceiptId, cancellationToken);
        await _storage.AddSyncQueueItemAsync(
            localReceiptId,
            operationType,
            JsonSerializer.Serialize(payload, JsonOptions),
            lastError,
            cancellationToken);

        await _operationLogger.LogAsync(
            "SyncQueued",
            "Чек добавлен в очередь синхронизации",
            pendingReceipt.ShiftId,
            pendingReceipt.LocalReceiptId,
            new { operationType, lastError },
            cancellationToken);

        return pendingReceipt;
    }

    private static bool IsErpUnavailable(ExternalApiException exception)
    {
        return exception.StatusCode >= 500;
    }

    private string GetWorkstationCode()
    {
        return _sessionState.WorkstationCode ?? string.Empty;
    }

    private static string? NormalizePaymentType(string paymentType)
    {
        return PaymentTypes.FirstOrDefault(x =>
            string.Equals(x, paymentType, StringComparison.OrdinalIgnoreCase));
    }

    private static string GetPaymentMessage(string paymentType)
    {
        return paymentType switch
        {
            "Cash" => "Оплата наличными прошла успешно",
            "Card" => "Оплата картой прошла успешно",
            "GiftCertificate" => "Оплата сертификатом прошла успешно",
            _ => "Оплата прошла успешно"
        };
    }

    private static IReadOnlyCollection<CashItemRequest> MergeItemsForErp(
        IEnumerable<CashItemRequest>? items)
    {
        return (items ?? Array.Empty<CashItemRequest>())
            .GroupBy(x => x.ProductId)
            .Select(group =>
            {
                var snapshot = group.First();
                var quantity = group.Sum(x => x.Quantity);

                return new CashItemRequest(
                    snapshot.ProductId,
                    quantity,
                    snapshot.Price,
                    snapshot.ProductName,
                    snapshot.Barcode);
            })
            .ToList();
    }
}
