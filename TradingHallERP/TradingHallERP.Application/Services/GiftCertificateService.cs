using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace TradingHallERP.Application.Services;

public sealed class GiftCertificateService
{
    private readonly IErpDbContext _dbContext;
    private readonly ILogger<GiftCertificateService> _logger;

    public GiftCertificateService(
        IErpDbContext dbContext,
        ILogger<GiftCertificateService>? logger = null)
    {
        _dbContext = dbContext;
        _logger = logger ?? NullLogger<GiftCertificateService>.Instance;
    }

    public async Task<GiftCertificateDto> GetByCodeAsync(string code, CancellationToken cancellationToken)
    {
        var normalizedCode = NormalizeCode(code);
        var certificate = await _dbContext.GiftCertificates
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Code == normalizedCode, cancellationToken);

        if (certificate is null)
        {
            throw new NotFoundException("gift_certificate_not_found", "Сертификат не найден");
        }

        return ToDto(certificate);
    }

    public async Task<ValidateGiftCertificateResponse> ValidateAsync(
        ValidateGiftCertificateRequest request,
        CancellationToken cancellationToken)
    {
        var certificate = await GetValidCertificateAsync(request.Code, request.Amount, cancellationToken);
        var creditedAmount = Math.Min(certificate.Balance, request.Amount);
        var willBurnAmount = Math.Max(0m, certificate.Balance - creditedAmount);
        var message = willBurnAmount > 0
            ? "Остаток сертификата сгорит после подтверждения чека"
            : "Сертификат доступен для оплаты";

        _logger.LogInformation(
            "Сертификат проверен: code={Code}, amount={Amount}, balance={Balance}, creditedAmount={CreditedAmount}, willBurnAmount={WillBurnAmount}, status={Status}",
            certificate.Code,
            request.Amount,
            certificate.Balance,
            creditedAmount,
            willBurnAmount,
            certificate.Status);

        return new ValidateGiftCertificateResponse(
            certificate.Code,
            certificate.InitialAmount,
            certificate.Balance,
            certificate.Status,
            request.Amount,
            creditedAmount,
            willBurnAmount,
            true,
            message);
    }

    public async Task<GiftCertificateDto> RedeemAsync(
        RedeemGiftCertificateRequest request,
        CancellationToken cancellationToken)
    {
        var certificate = await GetValidCertificateAsync(request.Code, request.Amount, cancellationToken);

        certificate.LastReceiptId = string.IsNullOrWhiteSpace(request.ReceiptId) ? null : request.ReceiptId.Trim();
        certificate.Balance = 0;
        certificate.Status = "Used";
        certificate.UsedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Сертификат списан при подтверждении оплаты: code={Code}, amount={Amount}, balance={Balance}, receiptId={ReceiptId}, status={Status}",
            certificate.Code,
            request.Amount,
            certificate.Balance,
            request.ReceiptId,
            certificate.Status);

        return ToDto(certificate);
    }

    private async Task<GiftCertificate> GetValidCertificateAsync(
        string code,
        decimal amount,
        CancellationToken cancellationToken)
    {
        var normalizedCode = NormalizeCode(code);
        if (amount <= 0)
        {
            throw new ValidationExceptionEx("Сумма оплаты сертификатом должна быть больше нуля");
        }

        var certificate = await _dbContext.GiftCertificates
            .FirstOrDefaultAsync(x => x.Code == normalizedCode, cancellationToken);

        if (certificate is null)
        {
            throw new ValidationExceptionEx("Сертификат не найден");
        }

        if (string.Equals(certificate.Status, "Used", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationExceptionEx("Сертификат уже использован");
        }

        if (!string.Equals(certificate.Status, "Active", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationExceptionEx("Сертификат заблокирован");
        }

        if (certificate.Balance <= 0)
        {
            throw new ValidationExceptionEx("Сертификат уже использован");
        }

        return certificate;
    }

    private static string NormalizeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ValidationExceptionEx("Введите код сертификата");
        }

        return code.Trim().ToUpperInvariant();
    }

    private static GiftCertificateDto ToDto(GiftCertificate certificate)
    {
        return new GiftCertificateDto(
            certificate.Id,
            certificate.Code,
            certificate.InitialAmount,
            certificate.Balance,
            certificate.Status,
            certificate.CreatedAt,
            certificate.UsedAt,
            certificate.LastReceiptId);
    }
}
