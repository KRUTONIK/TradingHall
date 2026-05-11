using CashDeskServer.Api.Models.Invoices;

namespace CashDeskServer.Api.Services.Invoices;

public interface IInvoiceService
{
    Task<CreateInvoiceResponse> CreateInvoiceAsync(string localReceiptId, CancellationToken cancellationToken);
    Task<InvoicePrintResponse> PrintInvoiceAsync(string invoiceNumber, CancellationToken cancellationToken);
    Task<InvoiceDto> GetInvoiceAsync(string invoiceNumber, CancellationToken cancellationToken);
    Task<InvoiceDto> GetReceiptInvoiceAsync(string localReceiptId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<InvoiceDto>> GetInvoicesByShiftAsync(string shiftId, CancellationToken cancellationToken);
}
