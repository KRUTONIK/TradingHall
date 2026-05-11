namespace CashDeskDesktop.App.Forms;

public sealed class InvoicePrintForm : ReceiptPrintForm
{
    public InvoicePrintForm(string text)
        : base("Товарная накладная", text)
    {
    }
}
