using System.Text.Json;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Messaging;
using CashDeskServer.Api.Services.Acquiring;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.Services.ProductCache;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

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
    private readonly IProductCacheService _productCacheService;
    private readonly IErpAvailabilityService _erpAvailabilityService;
    private readonly OfflineModeOptions _offlineModeOptions;
    private readonly ProductCacheOptions _productCacheOptions;
    private readonly ILogger<CashController> _logger;

    public CashController(
        ErpClient erpClient,
        CashDeskSessionState sessionState,
        ILocalCashDeskStorage storage,
        WorkstationCodeProvider workstationCodeProvider,
        IStripeAcquiringService? stripeAcquiringService = null,
        ICashOperationLogger? operationLogger = null,
        IProductCacheService? productCacheService = null,
        IErpAvailabilityService? erpAvailabilityService = null,
        IOptions<OfflineModeOptions>? offlineModeOptions = null,
        IOptions<ProductCacheOptions>? productCacheOptions = null,
        ILogger<CashController>? logger = null)
    {
        _erpClient = erpClient;
        _sessionState = sessionState;
        _storage = storage;
        _workstationCodeProvider = workstationCodeProvider;
        _stripeAcquiringService = stripeAcquiringService ?? new DisabledStripeAcquiringService();
        _operationLogger = operationLogger ?? NoopCashOperationLogger.Instance;
        _productCacheService = productCacheService ?? new DisabledProductCacheService();
        _erpAvailabilityService = erpAvailabilityService ?? new AlwaysOnlineErpAvailabilityService();
        _offlineModeOptions = offlineModeOptions?.Value ?? new OfflineModeOptions();
        _productCacheOptions = productCacheOptions?.Value ?? new ProductCacheOptions();
        _logger = logger ?? NullLogger<CashController>.Instance;
    }

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        var mode = await _erpAvailabilityService.GetCurrentModeAsync(cancellationToken);
        var availability = _erpAvailabilityService.GetSnapshot();
        var cacheStatus = await _productCacheService.GetStatusAsync(cancellationToken);

        return Ok(new CashDeskStatusResponse(
            mode,
            availability.ErpAvailable,
            availability.LastErpCheckAt,
            cacheStatus.LastProductCacheUpdateAt,
            cacheStatus.CachedProductsCount));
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
            return Unauthorized(new { error = "РЎРЅР°С‡Р°Р»Р° РЅСѓР¶РЅРѕ РІРѕР№С‚Рё РїРѕРґ РєР°СЃСЃРёСЂРѕРј" });
        }

        var workstationCode = GetWorkstationCode();
        if (string.IsNullOrWhiteSpace(workstationCode))
        {
            return BadRequest(new { error = "РЎРЅР°С‡Р°Р»Р° РЅСѓР¶РЅРѕ РїСЂРѕРІРµСЂРёС‚СЊ СЂР°Р±РѕС‡РµРµ РјРµСЃС‚Рѕ" });
        }

        var shift = await _storage.GetCurrentShiftAsync(workstationCode, cancellationToken);
        if (shift is null)
        {
            return BadRequest(new { error = "РЎРЅР°С‡Р°Р»Р° РЅСѓР¶РЅРѕ РѕС‚РєСЂС‹С‚СЊ СЃРјРµРЅСѓ" });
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
            "РЎРѕР·РґР°РЅ С‡РµСЂРЅРѕРІРёРє С‡РµРєР°",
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
            return BadRequest(new { error = "РљРѕР»РёС‡РµСЃС‚РІРѕ С‚РѕРІР°СЂР° РґРѕР»Р¶РЅРѕ Р±С‹С‚СЊ Р±РѕР»СЊС€Рµ РЅСѓР»СЏ" });
        }

        try
        {
            var product = await ResolveProductByIdAsync(request.ProductId, cancellationToken);
            if (product is null && !await _erpAvailabilityService.IsErpAvailableAsync(cancellationToken))
            {
                return NotFound(new { error = "ERP недоступна, а товар не найден в локальном кеше" });
            }

            if (product is null)
            {
                return NotFound(new { error = "РўРѕРІР°СЂ РЅРµ РЅР°Р№РґРµРЅ РІ ERP" });
            }

            var receipt = await _storage.AddDraftItemAsync(
                localReceiptId,
                product,
                request.Quantity,
                cancellationToken);

            await _operationLogger.LogAsync(
                "ReceiptItemAdded",
                "РўРѕРІР°СЂ РґРѕР±Р°РІР»РµРЅ РІ С‡РµРє",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new { request.ProductId, request.Quantity },
                cancellationToken);

            return Ok(receipt);
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = "РќРµ РїРѕР»СѓС‡РёР»РѕСЃСЊ РїРѕР»СѓС‡РёС‚СЊ С‚РѕРІР°СЂ РёР· ERP" });
        }
        catch (InvalidOperationException ex) when (ex.Message == "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ")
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
            return Unauthorized(new { error = "РЎРЅР°С‡Р°Р»Р° РІРѕР№РґРёС‚Рµ РїРѕРґ РєР°СЃСЃРёСЂРѕРј" });
        }

        if (string.IsNullOrWhiteSpace(barcode))
        {
            return BadRequest(new { error = "РЁС‚СЂРёС…РєРѕРґ РЅРµ СѓРєР°Р·Р°РЅ" });
        }

        try
        {
            var product = await ResolveProductByBarcodeAsync(barcode.Trim(), cancellationToken);
            if (product is null && !await _erpAvailabilityService.IsErpAvailableAsync(cancellationToken))
            {
                return NotFound(new { error = "ERP недоступна, а товар не найден в локальном кеше" });
            }

            if (product is null)
            {
                return NotFound(new { error = $"РўРѕРІР°СЂ СЃРѕ С€С‚СЂРёС…РєРѕРґРѕРј {barcode.Trim()} РЅРµ РЅР°Р№РґРµРЅ" });
            }

            return Ok(product);
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = "РќРµ СѓРґР°Р»РѕСЃСЊ РїРѕР»СѓС‡РёС‚СЊ С‚РѕРІР°СЂ РёР· ERP" });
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
            return BadRequest(new { error = "РЁС‚СЂРёС…РєРѕРґ РЅРµ СѓРєР°Р·Р°РЅ" });
        }

        if (request.Quantity <= 0)
        {
            return BadRequest(new { error = "РљРѕР»РёС‡РµСЃС‚РІРѕ С‚РѕРІР°СЂР° РґРѕР»Р¶РЅРѕ Р±С‹С‚СЊ Р±РѕР»СЊС€Рµ РЅСѓР»СЏ" });
        }

        try
        {
            var product = await ResolveProductByBarcodeAsync(request.Barcode.Trim(), cancellationToken);
            if (product is null && !await _erpAvailabilityService.IsErpAvailableAsync(cancellationToken))
            {
                return NotFound(new { error = "ERP недоступна, а товар не найден в локальном кеше" });
            }

            if (product is null)
            {
                return NotFound(new { error = "РўРѕРІР°СЂ РїРѕ С€С‚СЂРёС…РєРѕРґСѓ РЅРµ РЅР°Р№РґРµРЅ РІ ERP" });
            }

            var receipt = await _storage.AddDraftItemAsync(
                localReceiptId,
                product,
                request.Quantity,
                cancellationToken);

            await _operationLogger.LogAsync(
                "ReceiptItemAdded",
                "РўРѕРІР°СЂ РґРѕР±Р°РІР»РµРЅ РІ С‡РµРє",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new { request.Barcode, request.Quantity },
                cancellationToken);

            return Ok(receipt);
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = "РќРµ РїРѕР»СѓС‡РёР»РѕСЃСЊ РїРѕР»СѓС‡РёС‚СЊ С‚РѕРІР°СЂ РёР· ERP" });
        }
        catch (InvalidOperationException ex) when (ex.Message == "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ")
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
            return BadRequest(new { error = "РљРѕР»РёС‡РµСЃС‚РІРѕ С‚РѕРІР°СЂР° РґРѕР»Р¶РЅРѕ Р±С‹С‚СЊ Р±РѕР»СЊС€Рµ РЅСѓР»СЏ" });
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
                "РљРѕР»РёС‡РµСЃС‚РІРѕ С‚РѕРІР°СЂР° РёР·РјРµРЅРµРЅРѕ",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new { productId, request.Quantity },
                cancellationToken);

            return Ok(receipt);
        }
        catch (InvalidOperationException ex) when (ex.Message == "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ")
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
                "РўРѕРІР°СЂ СѓРґР°Р»С‘РЅ РёР· С‡РµРєР°",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new { productId },
                cancellationToken);

            return Ok(receipt);
        }
        catch (InvalidOperationException ex) when (ex.Message == "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ")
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
            return NotFound(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
        }

        if (receipt.Status != "Draft")
        {
            return BadRequest(new { error = "Р Р°СЃСЃС‡РёС‚Р°С‚СЊ РјРѕР¶РЅРѕ С‚РѕР»СЊРєРѕ С‡РµСЂРЅРѕРІРёРє С‡РµРєР°" });
        }

        if (receipt.Items.Count == 0)
        {
            return BadRequest(new { error = "Р’ С‡РµРєРµ РЅРµС‚ С‚РѕРІР°СЂРѕРІ" });
        }

        var erpItems = MergeItemsForErp(receipt.Items);
        var erpInitialAmount = erpItems.Sum(x => x.LineTotal);
        var correlationId = $"cashdesk-{receipt.LocalReceiptId}-{Guid.NewGuid():N}";

        if (await ShouldUseOfflineModeAsync(cancellationToken))
        {
            var offlineMessage = "ERP недоступна. Чек рассчитан без лояльности и будет синхронизирован позже.";
            var offlineReceipt = await _storage.MarkReceiptReadyForOfflinePaymentAsync(
                localReceiptId,
                offlineMessage,
                cancellationToken);

            await _operationLogger.LogAsync(
                "ReceiptCalculatedOffline",
                "Чек рассчитан без лояльности",
                offlineReceipt.ShiftId,
                offlineReceipt.LocalReceiptId,
                new { offlineReceipt.InitialAmount, offlineReceipt.FinalAmount, offlineReceipt.SyncStatus },
                cancellationToken);

            return Ok(new SendReceiptToErpResponse(
                offlineReceipt.LocalReceiptId,
                offlineReceipt.ErpReceiptId,
                offlineReceipt.CorrelationId,
                offlineReceipt.Status,
                offlineMessage,
                offlineReceipt));
        }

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
                "РћС‚РїСЂР°РІР»СЏРµРј С‡РµРє РІ ERP: localReceiptId={LocalReceiptId}, correlationId={CorrelationId}, itemsCount={ItemsCount}, initialAmount={InitialAmount}, endpoint={Endpoint}",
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
                    "Р›РѕРєР°Р»СЊРЅС‹Р№ С‡РµРє СЃРІСЏР·Р°РЅ СЃ ERP: localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, correlationId={CorrelationId}",
                    waitingReceipt.LocalReceiptId,
                    waitingReceipt.ErpReceiptId,
                    waitingReceipt.CorrelationId);
            }

            if (!IsAcceptedErpSubmitStatus(erpResult.Status))
            {
                await _storage.MarkReceiptFailedAsync(
                    localReceiptId,
                    $"ERP РІРµСЂРЅСѓР»Р° СЃС‚Р°С‚СѓСЃ {erpResult.Status}",
                    cancellationToken);

                return BadRequest(new
                {
                    error = "РќРµ РїРѕР»СѓС‡РёР»РѕСЃСЊ СЂР°СЃСЃС‡РёС‚Р°С‚СЊ С‡РµРє С‡РµСЂРµР· ERP",
                    details = $"ERP РІРµСЂРЅСѓР»Р° СЃС‚Р°С‚СѓСЃ {erpResult.Status}"
                });
            }

            await _operationLogger.LogAsync(
                "ReceiptCalculated",
                "Р§РµРє РѕС‚РїСЂР°РІР»РµРЅ РІ ERP, Р¶РґС‘Рј РѕР±СЂР°Р±РѕС‚РєСѓ Р»РѕСЏР»СЊРЅРѕСЃС‚Рё",
                waitingReceipt.ShiftId,
                waitingReceipt.LocalReceiptId,
                new { waitingReceipt.ErpReceiptId, waitingReceipt.InitialAmount, correlationId, erpResult.Status },
                cancellationToken);

            _logger.LogInformation(
                "Р§РµРє РѕС‚РїСЂР°РІР»РµРЅ РІ ERP: localReceiptId={LocalReceiptId}, correlationId={CorrelationId}, erpReceiptId={ErpReceiptId}, erpStatus={ErpStatus}, localStatus={LocalStatus}",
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
                "Р§РµРє РѕС‚РїСЂР°РІР»РµРЅ РІ ERP, Р¶РґС‘Рј РѕР±СЂР°Р±РѕС‚РєСѓ Р»РѕСЏР»СЊРЅРѕСЃС‚Рё",
                waitingReceipt));
        }
        catch (ExternalApiException ex)
        {
            if (IsErpUnavailable(ex) && _productCacheOptions.AllowOfflineMode && _offlineModeOptions.Enabled)
            {
                var offlineMessage = "ERP недоступна. Чек рассчитан без лояльности и будет синхронизирован позже.";
                var offlineReceipt = await _storage.MarkReceiptReadyForOfflinePaymentAsync(
                    localReceiptId,
                    offlineMessage,
                    cancellationToken);

                return Ok(new SendReceiptToErpResponse(
                    offlineReceipt.LocalReceiptId,
                    offlineReceipt.ErpReceiptId,
                    offlineReceipt.CorrelationId,
                    offlineReceipt.Status,
                    offlineMessage,
                    offlineReceipt));
            }

            await _storage.MarkReceiptFailedAsync(
                localReceiptId,
                ex.Details ?? ex.Message,
                cancellationToken);

            return StatusCode(ex.StatusCode, new
            {
                error = "РќРµ СѓРґР°Р»РѕСЃСЊ РѕС‚РїСЂР°РІРёС‚СЊ С‡РµРє РІ ERP",
                details = ex.Details ?? ex.Message
            });
        }
        catch (InvalidOperationException ex) when (ex.Message == "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ")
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
            return BadRequest(new { error = "Р’ С‡РµРєРµ РґРѕР»Р¶РµРЅ Р±С‹С‚СЊ С…РѕС‚СЏ Р±С‹ РѕРґРёРЅ С‚РѕРІР°СЂ" });
        }

        if (request.Items.Any(x => x.Quantity <= 0 || x.Price <= 0))
        {
            return BadRequest(new { error = "РљРѕР»РёС‡РµСЃС‚РІРѕ Рё С†РµРЅР° С‚РѕРІР°СЂР° РґРѕР»Р¶РЅС‹ Р±С‹С‚СЊ Р±РѕР»СЊС€Рµ РЅСѓР»СЏ" });
        }

        if (request.InitialAmount <= 0)
        {
            return BadRequest(new { error = "РЎСѓРјРјР° С‡РµРєР° РґРѕР»Р¶РЅР° Р±С‹С‚СЊ Р±РѕР»СЊС€Рµ РЅСѓР»СЏ" });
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
                return BadRequest(new { error = "ERP РЅРµ СЃРјРѕРі СЂР°СЃСЃС‡РёС‚Р°С‚СЊ С‡РµРє", details = $"ERP РІРµСЂРЅСѓР»Р° СЃС‚Р°С‚СѓСЃ {erpResult.Status}" });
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
                "Р§РµРє СЂР°СЃСЃС‡РёС‚Р°РЅ С‡РµСЂРµР· ERP",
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
            return BadRequest(new { error = "РЎСѓРјРјР° РѕРїР»Р°С‚С‹ РґРѕР»Р¶РЅР° Р±С‹С‚СЊ Р±РѕР»СЊС€Рµ РЅСѓР»СЏ" });
        }

        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
        }

        if (receipt.Status == "Paid")
        {
            return BadRequest(new { error = "Р§РµРє СѓР¶Рµ РѕРїР»Р°С‡РµРЅ" });
        }

        if (receipt.Status != "ReadyForPayment" && receipt.Status != "PartiallyPaid")
        {
            return BadRequest(new { error = "Р§РµРє РµС‰С‘ РЅРµ РіРѕС‚РѕРІ Рє РѕРїР»Р°С‚Рµ" });
        }

        var remainingAmount = receipt.FinalAmount - receipt.PaidAmount;
        if (remainingAmount <= 0)
        {
            return BadRequest(new { error = "Р§РµРє СѓР¶Рµ РѕРїР»Р°С‡РµРЅ" });
        }

        if (request.Amount > remainingAmount)
        {
            return BadRequest(new { error = "РљР°СЂС‚РѕР№ РЅРµР»СЊР·СЏ РѕРїР»Р°С‚РёС‚СЊ Р±РѕР»СЊС€Рµ РѕСЃС‚Р°С‚РєР° РїРѕ С‡РµРєСѓ" });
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
                "РЎРѕР·РґР°РЅ РїР»Р°С‚С‘Р¶ РєР°СЂС‚РѕР№ С‡РµСЂРµР· СЌРєРІР°Р№СЂРёРЅРі",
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
                "РќРµ СѓРґР°Р»РѕСЃСЊ СЃРѕР·РґР°С‚СЊ РїР»Р°С‚С‘Р¶ Stripe: localReceiptId={LocalReceiptId}, amount={Amount}",
                localReceiptId,
                request.Amount);
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "РќРµ СѓРґР°Р»РѕСЃСЊ СЃРѕР·РґР°С‚СЊ РїР»Р°С‚С‘Р¶ Stripe" });
        }
    }

    [HttpGet("payments/{paymentId}/status")]
    public async Task<IActionResult> GetCardPaymentStatus(
        [FromRoute] string paymentId,
        CancellationToken cancellationToken)
    {
        if (!_sessionState.IsCashierLoggedIn)
        {
            return Unauthorized(new { error = "РЎРЅР°С‡Р°Р»Р° РЅСѓР¶РЅРѕ РІРѕР№С‚Рё РїРѕРґ РєР°СЃСЃРёСЂРѕРј" });
        }

        var externalPayment = await _storage.GetExternalPaymentAsync(paymentId, cancellationToken);
        if (externalPayment is null)
        {
            return NotFound(new { error = "РџР»Р°С‚С‘Р¶ РЅРµ РЅР°Р№РґРµРЅ" });
        }

        if (externalPayment.Status is "Ignored" or "Conflict" or "AlreadyPaid")
        {
            var completedReceipt = await _storage.GetReceiptAsync(externalPayment.LocalReceiptId, null, cancellationToken);
            return Ok(new CardPaymentStatusResponse(
                externalPayment.ProviderPaymentId,
                externalPayment.Provider,
                "AlreadyPaid",
                false,
                "Р§РµРє СѓР¶Рµ РѕРїР»Р°С‡РµРЅ РґСЂСѓРіРёРј СЃРїРѕСЃРѕР±РѕРј",
                completedReceipt));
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
                return NotFound(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
            }

            var hasLinkedPayment = receipt.Payments.Any(x =>
                string.Equals(x.ExternalProvider, updatedPayment.Provider, StringComparison.OrdinalIgnoreCase)
                && string.Equals(x.ExternalPaymentId, updatedPayment.ProviderPaymentId, StringComparison.OrdinalIgnoreCase));

            if (status.Status == "Succeeded")
            {
                if (!hasLinkedPayment)
                {
                    if (IsReceiptClosedForAdditionalPayments(receipt))
                    {
                        updatedPayment = await _storage.UpdateExternalPaymentStatusAsync(
                            updatedPayment.ProviderPaymentId,
                            updatedPayment.ProviderPaymentIntentId,
                            "Ignored",
                            updatedPayment.PaidAt,
                            "Р§РµРє СѓР¶Рµ РѕРїР»Р°С‡РµРЅ РґСЂСѓРіРёРј СЃРїРѕСЃРѕР±РѕРј",
                            cancellationToken);

                        await _operationLogger.LogAsync(
                            "PaymentIgnored",
                            "РџРѕР·РґРЅРёР№ Stripe-пР»Р°С‚С‘Р¶ РїРѕРјРµС‡РµРЅ РєР°Рє ignored, С‚Р°Рє РєР°Рє С‡РµРє СѓР¶Рµ РѕРїР»Р°С‡РµРЅ РґСЂСѓРіРёРј СЃРїРѕСЃРѕР±РѕРј",
                            receipt.ShiftId,
                            receipt.LocalReceiptId,
                            new
                            {
                                updatedPayment.Provider,
                                updatedPayment.ProviderPaymentId,
                                updatedPayment.Amount,
                                updatedPayment.Status
                            },
                            cancellationToken);

                        return Ok(new CardPaymentStatusResponse(
                            updatedPayment.ProviderPaymentId,
                            updatedPayment.Provider,
                            "AlreadyPaid",
                            false,
                            "Р§РµРє СѓР¶Рµ РѕРїР»Р°С‡РµРЅ РґСЂСѓРіРёРј СЃРїРѕСЃРѕР±РѕРј",
                            receipt));
                    }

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
                        "РћРїР»Р°С‚Р° РєР°СЂС‚РѕР№ РїСЂРѕС€Р»Р° СѓСЃРїРµС€РЅРѕ",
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
                    "РћРїР»Р°С‚Р° РєР°СЂС‚РѕР№ РїСЂРѕС€Р»Р° СѓСЃРїРµС€РЅРѕ",
                    receipt));
            }

            return Ok(new CardPaymentStatusResponse(
                updatedPayment.ProviderPaymentId,
                updatedPayment.Provider,
                updatedPayment.Status,
                false,
                GetStripePaymentStatusMessage(updatedPayment.Status, status.ErrorMessage),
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
                "РќРµ СѓРґР°Р»РѕСЃСЊ РїСЂРѕРІРµСЂРёС‚СЊ РїР»Р°С‚С‘Р¶ Stripe: paymentId={PaymentId}",
                paymentId);
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "РќРµ СѓРґР°Р»РѕСЃСЊ РїСЂРѕРІРµСЂРёС‚СЊ РїР»Р°С‚С‘Р¶ Stripe" });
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
            return BadRequest(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
        }

        var paymentType = NormalizePaymentType(request.PaymentType);
        if (paymentType is null)
        {
            return BadRequest(new { error = "РќРµРїРѕРґРґРµСЂР¶РёРІР°РµРјС‹Р№ С‚РёРї РѕРїР»Р°С‚С‹" });
        }

        if (paymentType == "Card")
        {
            return BadRequest(new { error = "Р”Р»СЏ РѕРїР»Р°С‚С‹ РєР°СЂС‚РѕР№ СЃРѕР·РґР°Р№С‚Рµ РїР»Р°С‚С‘Р¶ С‡РµСЂРµР· СЌРєРІР°Р№СЂРёРЅРі" });
        }

        var certificateCode = string.IsNullOrWhiteSpace(request.CertificateCode)
            ? null
            : request.CertificateCode.Trim();
        if (paymentType == "GiftCertificate" && string.IsNullOrWhiteSpace(certificateCode))
        {
            return BadRequest(new { error = "Р’РІРµРґРёС‚Рµ РєРѕРґ СЃРµСЂС‚РёС„РёРєР°С‚Р°" });
        }

        try
        {
            var currentReceipt = await _storage.GetReceiptAsync(request.LocalReceiptId, null, cancellationToken);
            if (currentReceipt is not null && currentReceipt.IsOfflineCreated)
            {
                if (paymentType == "Cash" && !_offlineModeOptions.AllowCash)
                {
                    return BadRequest(new { error = "Оплата наличными недоступна в offline-режиме." });
                }

                if (paymentType == "Card" && !_offlineModeOptions.AllowCard)
                {
                    return BadRequest(new { error = "Оплата картой недоступна в offline-режиме." });
                }
            }
            if (currentReceipt is null)
            {
                return NotFound(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
            }

            if (currentReceipt.Status == "Paid")
            {
                return BadRequest(new { error = "Р§РµРє СѓР¶Рµ РѕРїР»Р°С‡РµРЅ" });
            }

            if (currentReceipt.Status != "ReadyForPayment" && currentReceipt.Status != "PartiallyPaid")
            {
                return BadRequest(new { error = "Р§РµРє РµС‰С‘ РЅРµ РіРѕС‚РѕРІ Рє РѕРїР»Р°С‚Рµ" });
            }

            if (request.Amount <= 0)
            {
                return BadRequest(new { error = paymentType == "Cash"
                    ? "Р’РІРµРґРёС‚Рµ СЃСѓРјРјСѓ, РєРѕС‚РѕСЂСѓСЋ РґР°Р» РїРѕРєСѓРїР°С‚РµР»СЊ"
                    : "РЎСѓРјРјР° РѕРїР»Р°С‚С‹ РґРѕР»Р¶РЅР° Р±С‹С‚СЊ Р±РѕР»СЊС€Рµ РЅСѓР»СЏ" });
            }

            var remainingBeforePayment = currentReceipt.FinalAmount - currentReceipt.PaidAmount;
            if (remainingBeforePayment <= 0)
            {
                return BadRequest(new { error = "Р§РµРє СѓР¶Рµ РѕРїР»Р°С‡РµРЅ" });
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
                return BadRequest(new { error = "РљР°СЂС‚РѕР№ РЅРµР»СЊР·СЏ РѕРїР»Р°С‚РёС‚СЊ Р±РѕР»СЊС€Рµ РѕСЃС‚Р°С‚РєР° РїРѕ С‡РµРєСѓ" });
            }

            if (paymentType == "GiftCertificate" && currentReceipt.IsOfflineCreated && !_offlineModeOptions.AllowCertificate)
            {
                return BadRequest(new { error = "Оплата сертификатом недоступна в offline-режиме, потому что сертификат нужно проверить в ERP." });
            }

            if (paymentType == "GiftCertificate")
            {
                var validation = await _erpClient.ValidateGiftCertificateAsync(
                    new ValidateGiftCertificateRequest(certificateCode!, remainingBeforePayment),
                    _sessionState.CashierToken!,
                    cancellationToken);

                _logger.LogInformation(
                    "РЎРµСЂС‚РёС„РёРєР°С‚ РїСЂРѕРІРµСЂРµРЅ: localReceiptId={LocalReceiptId}, certificateCode={CertificateCode}, amount={Amount}, balance={Balance}, status={Status}",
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
                    return BadRequest(new { error = "РЎРµСЂС‚РёС„РёРєР°С‚ СѓР¶Рµ РёСЃРїРѕР»СЊР·РѕРІР°РЅ" });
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
                    "РЎРµСЂС‚РёС„РёРєР°С‚ РїСЂРёРјРµРЅС‘РЅ Рє РѕРїР»Р°С‚Рµ: localReceiptId={LocalReceiptId}, certificateCode={CertificateCode}, creditedAmount={CreditedAmount}, burnedAmount={BurnedAmount}",
                    receipt.LocalReceiptId,
                    certificateCode,
                    creditedAmount,
                    burnedAmount);
            }

            await _operationLogger.LogAsync(
                "PaymentAccepted",
                "РћРїР»Р°С‚Р° РїСЂРёРЅСЏС‚Р°",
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
        catch (InvalidOperationException ex) when (ex.Message == "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ")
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
            return Unauthorized(new { error = "РЎРЅР°С‡Р°Р»Р° РІРѕР№РґРёС‚Рµ РїРѕРґ РєР°СЃСЃРёСЂРѕРј" });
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
            return NotFound(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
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
        catch (InvalidOperationException ex) when (ex.Message == "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ")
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
            return NotFound(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
        }

        if (receipt.Status == "PartiallyPaid")
        {
            return BadRequest(new { error = "Р§РµРє СѓР¶Рµ С‡Р°СЃС‚РёС‡РЅРѕ РѕРїР»Р°С‡РµРЅ. РЎРЅР°С‡Р°Р»Р° РІС‹РїРѕР»РЅРёС‚Рµ РІРѕР·РІСЂР°С‚ РѕРїР»Р°С‚С‹." });
        }

        if (receipt.Status is "Paid" or "Confirmed" or "Fiscalized")
        {
            return BadRequest(new { error = "Р­С‚РѕС‚ С‡РµРє СѓР¶Рµ Р·Р°РІРµСЂС€С‘РЅ, РѕС‚РјРµРЅРёС‚СЊ РµРіРѕ РЅРµР»СЊР·СЏ" });
        }

        if (receipt.Status == "ReadyForPayment" && receipt.ErpReceiptId > 0)
        {
            var payload = new ErpRollbackReceiptRequest(
                receipt.ErpReceiptId,
                GetWorkstationCode(),
                "РћС‚РјРµРЅР° С‡РµРєР° СЃРѕ СЃС‚РѕСЂРѕРЅС‹ РєР°СЃСЃС‹",
                receipt.CorrelationId);

            try
            {
                await _erpClient.RollbackAsync(payload, _sessionState.CashierToken!, cancellationToken);
            }
            catch (ExternalApiException ex)
            {
                return StatusCode(ex.StatusCode, new
                {
                    error = "РќРµ РїРѕР»СѓС‡РёР»РѕСЃСЊ РѕС‚РјРµРЅРёС‚СЊ С‡РµРє С‡РµСЂРµР· ERP",
                    details = ex.Details ?? ex.Message
                });
            }
        }

        try
        {
            var cancelledReceipt = await _storage.CancelReceiptAsync(localReceiptId, cancellationToken);
            await _operationLogger.LogAsync(
                "ReceiptRolledBack",
                "Р§РµРє РѕС‚РјРµРЅС‘РЅ",
                cancelledReceipt.ShiftId,
                cancelledReceipt.LocalReceiptId,
                new { cancelledReceipt.ErpReceiptId, cancelledReceipt.Status },
                cancellationToken);

            return Ok(new CancelReceiptResponse(cancelledReceipt, "Р§РµРє РѕС‚РјРµРЅС‘РЅ"));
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
            return NotFound(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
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
            return NotFound(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
        }

        if (receipt.Status == "Confirmed" || receipt.Status == "Fiscalized")
        {
            return BadRequest(new { error = "РџРѕРєСѓРїРєР° СѓР¶Рµ РїРѕРґС‚РІРµСЂР¶РґРµРЅР°" });
        }

        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? "РћС‚РєР°С‚ СЃРѕ СЃС‚РѕСЂРѕРЅС‹ РєР°СЃСЃС‹"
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
                "Р§РµРє РѕС‚РєР°С‚Р°РЅ",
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
                message = "РћС‚РєР°С‚ СЃРѕС…СЂР°РЅС‘РЅ Р»РѕРєР°Р»СЊРЅРѕ, РЅРѕ ERP СЃРµР№С‡Р°СЃ РЅРµРґРѕСЃС‚СѓРїРЅР°. РћРїРµСЂР°С†РёСЏ Р±СѓРґРµС‚ РѕС‚РїСЂР°РІР»РµРЅР° РїРѕР·Р¶Рµ.",
                receipt = pendingReceipt
            });
        }
        catch (ExternalApiException ex)
        {
            _logger.LogWarning(
                ex,
                "ERP РѕС‚РєР»РѕРЅРёР»Р° РїРѕРґС‚РІРµСЂР¶РґРµРЅРёРµ РѕРїР»Р°С‚С‹: endpoint={Endpoint}, statusCode={StatusCode}, details={Details}, localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, correlationId={CorrelationId}",
                "/api/sales/confirm",
                ex.StatusCode,
                ex.Details ?? ex.Message,
                receipt.LocalReceiptId,
                receipt.ErpReceiptId,
                receipt.CorrelationId);

            return StatusCode(ex.StatusCode, new
            {
                error = "РќРµ СѓРґР°Р»РѕСЃСЊ РѕС‚РїСЂР°РІРёС‚СЊ РїРѕРґС‚РІРµСЂР¶РґРµРЅРёРµ РѕРїР»Р°С‚С‹ РІ ERP",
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
            return BadRequest(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
        }

        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Р§РµРє РЅРµ РЅР°Р№РґРµРЅ" });
        }

        if (receipt.Status == "Confirmed" || receipt.Status == "Fiscalized")
        {
            return BadRequest(new { error = "РџРѕРєСѓРїРєР° СѓР¶Рµ РїРѕРґС‚РІРµСЂР¶РґРµРЅР°" });
        }

        if (receipt.Status == "Failed")
        {
            return BadRequest(new { error = "Р§РµРє РІ РѕС€РёР±РѕС‡РЅРѕРј СЃС‚Р°С‚СѓСЃРµ, РѕРїР»Р°С‚Сѓ РїРѕРґС‚РІРµСЂРґРёС‚СЊ РЅРµР»СЊР·СЏ" });
        }

        if (receipt.Status is "Draft" or "SentToErp" or "WaitingForLoyalty" or "Cancelled" or "RolledBack")
        {
            return BadRequest(new { error = "Р§РµРє РµС‰С‘ РЅРµ РіРѕС‚РѕРІ Рє РїРѕРґС‚РІРµСЂР¶РґРµРЅРёСЋ РѕРїР»Р°С‚С‹" });
        }

        if (receipt.Status == "CompletedOffline")
        {
            return Ok(new
            {
                Receipt = receipt,
                Message = "Чек ожидает синхронизации с ERP"
            });
        }

        if (receipt.Status == "Paid" && receipt.SyncStatus is "Pending" or "Processing" or "Failed")
        {
            return Ok(new
            {
                Receipt = receipt,
                Message = "Подтверждение оплаты ожидает отправки в ERP"
            });
        }

        if (receipt.Status is "SyncPending" or "SyncFailed")
        {
            return Ok(new
            {
                Receipt = receipt,
                Message = receipt.IsOfflineCreated
                    ? "Чек ожидает синхронизации с ERP"
                    : "Подтверждение оплаты ожидает отправки в ERP"
            });
        }

        if (receipt.Status == "CompletedOffline")
        {
            return BadRequest(new { error = "РЎРЅР°С‡Р°Р»Р° РѕРїР»Р°С‚РёС‚Рµ С‡РµРє" });
        }

        if (receipt.IsOfflineCreated && receipt.ErpReceiptId <= 0)
        {
            return await ConfirmOfflineReceiptAsync(receipt, cancellationToken);
        }

        if (receipt.ErpReceiptId <= 0)
        {
            return BadRequest(new { error = "РЈ С‡РµРєР° РЅРµС‚ ERP ID, РЅРµР»СЊР·СЏ РїРѕРґС‚РІРµСЂРґРёС‚СЊ РѕРїР»Р°С‚Сѓ" });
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
                "РћС‚РїСЂР°РІР»СЏРµРј РїРѕРґС‚РІРµСЂР¶РґРµРЅРёРµ РѕРїР»Р°С‚С‹ РІ ERP: endpoint={Endpoint}, localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, correlationId={CorrelationId}, workstationCode={WorkstationCode}, paymentType={PaymentType}, paidAmount={PaidAmount}, finalAmount={FinalAmount}",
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
                return BadRequest(new { error = "ERP РЅРµ РїРѕРґС‚РІРµСЂРґРёР» РїРѕРєСѓРїРєСѓ" });
            }

            var confirmedReceipt = await _storage.MarkReceiptConfirmedAsync(receipt.LocalReceiptId, cancellationToken);
            await _operationLogger.LogAsync(
                "ReceiptConfirmed",
                "РџРѕРєСѓРїРєР° РїРѕРґС‚РІРµСЂР¶РґРµРЅР°",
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
                "РќРµ СѓРґР°Р»РѕСЃСЊ РѕС‚РїСЂР°РІРёС‚СЊ РїРѕРґС‚РІРµСЂР¶РґРµРЅРёРµ РѕРїР»Р°С‚С‹ РІ ERP: endpoint={Endpoint}, statusCode={StatusCode}, details={Details}, localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, correlationId={CorrelationId}",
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
                message = "РќРµ СѓРґР°Р»РѕСЃСЊ РѕС‚РїСЂР°РІРёС‚СЊ РїРѕРґС‚РІРµСЂР¶РґРµРЅРёРµ РѕРїР»Р°С‚С‹ РІ ERP. Р§РµРє СЃРѕС…СЂР°РЅС‘РЅ Р»РѕРєР°Р»СЊРЅРѕ Рё Р±СѓРґРµС‚ РѕС‚РїСЂР°РІР»РµРЅ РїРѕР·Р¶Рµ.",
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

    private async Task<IActionResult> ConfirmOfflineReceiptAsync(
        LocalReceipt receipt,
        CancellationToken cancellationToken)
    {
        var completedReceipt = receipt.Status == "CompletedOffline"
            ? receipt
            : await _storage.MarkReceiptCompletedOfflineAsync(
                receipt.LocalReceiptId,
                "Чек будет синхронизирован после восстановления ERP",
                cancellationToken);
        var payload = BuildOfflineImportPayload(completedReceipt);
        var pendingReceipt = await SavePendingSyncAsync(
            completedReceipt.LocalReceiptId,
            "SubmitOfflineReceipt",
            payload,
            "Чек будет синхронизирован после восстановления ERP",
            cancellationToken);

        return StatusCode(StatusCodes.Status202Accepted, new
        {
            message = "ERP недоступна. Чек сохранён локально и будет синхронизирован после восстановления ERP.",
            receipt = pendingReceipt
        });
    }

    private ErpImportOfflineReceiptRequest BuildOfflineImportPayload(LocalReceipt receipt)
    {
        var items = MergeItemsForErp(receipt.Items);
        var payments = receipt.Payments
            .OrderBy(x => x.PaidAt)
            .ThenBy(x => x.Id)
            .Select(x => new ErpReceiptPaymentRequest(
                x.PaymentType,
                x.Amount,
                x.PaidAt,
                x.CertificateCode))
            .ToList();
        var paidAt = receipt.Payments
            .OrderByDescending(x => x.PaidAt)
            .FirstOrDefault()
            ?.PaidAt;

        return new ErpImportOfflineReceiptRequest(
            "POS",
            receipt.InitialAmount,
            receipt.FinalAmount,
            receipt.WorkstationCode,
            items,
            receipt.LocalReceiptId,
            receipt.CashierLogin,
            receipt.CashierName,
            receipt.ShiftId,
            receipt.CustomerPhone,
            receipt.PaymentType,
            receipt.PaidAmount,
            paidAt ?? DateTime.UtcNow,
            payments,
            true,
            false);
    }

    private async Task<ErpProductDto?> ResolveProductByBarcodeAsync(string barcode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return null;
        }

        var cached = await _productCacheService.GetByBarcodeAsync(barcode, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        if (await ShouldUseOfflineModeAsync(cancellationToken) || string.IsNullOrWhiteSpace(_sessionState.CashierToken))
        {
            return null;
        }

        var online = await _erpClient.GetProductByBarcodeAsync(barcode, _sessionState.CashierToken!, cancellationToken);
        if (online is not null)
        {
            await _productCacheService.UpsertProductAsync(online, cancellationToken);
        }

        return online;
    }

    private async Task<ErpProductDto?> ResolveProductByIdAsync(int productId, CancellationToken cancellationToken)
    {
        var cached = await _productCacheService.GetByErpProductIdAsync(productId, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        if (await ShouldUseOfflineModeAsync(cancellationToken) || string.IsNullOrWhiteSpace(_sessionState.CashierToken))
        {
            return null;
        }

        var online = await _erpClient.GetProductByIdAsync(productId, _sessionState.CashierToken!, cancellationToken);
        if (online is not null)
        {
            await _productCacheService.UpsertProductAsync(online, cancellationToken);
        }

        return online;
    }

    private async Task<bool> ShouldUseOfflineModeAsync(CancellationToken cancellationToken)
    {
        if (!_offlineModeOptions.Enabled || !_productCacheOptions.AllowOfflineMode)
        {
            return false;
        }

        return !await _erpAvailabilityService.IsErpAvailableAsync(cancellationToken);
    }

    private async Task<(IActionResult? Result, string? ShiftId)> CheckCashReadinessAsync(CancellationToken cancellationToken)
    {
        if (!_sessionState.IsCashierLoggedIn)
        {
            return (Unauthorized(new { error = "РЎРЅР°С‡Р°Р»Р° РІРѕР№РґРёС‚Рµ РїРѕРґ РєР°СЃСЃРёСЂРѕРј" }), null);
        }

        var workstationCode = GetWorkstationCode();
        if (string.IsNullOrWhiteSpace(workstationCode))
        {
            return (BadRequest(new { error = "Р Р°Р±РѕС‡РµРµ РјРµСЃС‚Рѕ РєР°СЃСЃС‹ РµС‰С‘ РЅРµ РїСЂРёРІСЏР·Р°РЅРѕ" }), null);
        }

        var shift = await _storage.GetCurrentShiftAsync(workstationCode, cancellationToken);
        if (shift is null)
        {
            return (BadRequest(new { error = "РЎРЅР°С‡Р°Р»Р° РѕС‚РєСЂРѕР№С‚Рµ СЃРјРµРЅСѓ" }), null);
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
                "РџСЂРѕРІРµСЂСЏРµРј СЃС‚Р°С‚СѓСЃ С‡РµРєР° РІ ERP РґР»СЏ Р»РѕРєР°Р»СЊРЅРѕРіРѕ GET: localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, localStatus={Status}",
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
                    "ERP РїРѕРєР° РЅРµ РІРµСЂРЅСѓР»Р° С„РёРЅР°Р»СЊРЅС‹Р№ СЃС‚Р°С‚СѓСЃ С‡РµРєР°: localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, erpStatus={ErpStatus}",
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
                    "Р§РµРє РѕР±РЅРѕРІР»С‘РЅ С‡РµСЂРµР· polling ERP: localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}, status={Status}",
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
                "РќРµ СѓРґР°Р»РѕСЃСЊ РїРѕР»СѓС‡РёС‚СЊ РѕР±РЅРѕРІР»С‘РЅРЅС‹Р№ С‡РµРє РёР· ERP: localReceiptId={LocalReceiptId}, erpReceiptId={ErpReceiptId}",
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
            "Р§РµРє РґРѕР±Р°РІР»РµРЅ РІ РѕС‡РµСЂРµРґСЊ СЃРёРЅС…СЂРѕРЅРёР·Р°С†РёРё",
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

    private static bool IsReceiptClosedForAdditionalPayments(LocalReceipt receipt)
    {
        return receipt.PaidAmount >= receipt.FinalAmount
            || receipt.Status is "Paid" or "CompletedOffline" or "Confirmed" or "Fiscalized" or "SyncPending" or "SyncFailed";
    }

    private static string GetStripePaymentStatusMessage(string status, string? providerMessage)
    {
        return status switch
        {
            "Canceled" => "РџР»Р°С‚С‘Р¶ Stripe РѕС‚РјРµРЅС‘РЅ",
            "Expired" => "РџР»Р°С‚С‘Р¶ Stripe РёСЃС‚С‘Рє",
            "AlreadyPaid" or "Ignored" or "Conflict" => "Р§РµРє СѓР¶Рµ РѕРїР»Р°С‡РµРЅ РґСЂСѓРіРёРј СЃРїРѕСЃРѕР±РѕРј",
            "Failed" when !string.IsNullOrWhiteSpace(providerMessage) => providerMessage,
            "Failed" => "РџР»Р°С‚С‘Р¶ Stripe РЅРµ Р·Р°РІРµСЂС€С‘РЅ. РњРѕР¶РЅРѕ РІС‹Р±СЂР°С‚СЊ РґСЂСѓРіРѕР№ СЃРїРѕСЃРѕР± РѕРїР»Р°С‚С‹.",
            _ => "РџР»Р°С‚С‘Р¶ Stripe РїРѕРєР° РЅРµ РїРѕРґС‚РІРµСЂР¶РґС‘РЅ"
        };
    }

    private static string GetPaymentMessage(string paymentType)
    {
        return paymentType switch
        {
            "Cash" => "РћРїР»Р°С‚Р° РЅР°Р»РёС‡РЅС‹РјРё РїСЂРѕС€Р»Р° СѓСЃРїРµС€РЅРѕ",
            "Card" => "РћРїР»Р°С‚Р° РєР°СЂС‚РѕР№ РїСЂРѕС€Р»Р° СѓСЃРїРµС€РЅРѕ",
            "GiftCertificate" => "РћРїР»Р°С‚Р° СЃРµСЂС‚РёС„РёРєР°С‚РѕРј РїСЂРѕС€Р»Р° СѓСЃРїРµС€РЅРѕ",
            _ => "РћРїР»Р°С‚Р° РїСЂРѕС€Р»Р° СѓСЃРїРµС€РЅРѕ"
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

