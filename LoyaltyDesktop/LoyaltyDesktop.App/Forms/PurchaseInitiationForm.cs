using System.ComponentModel;
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace LoyaltyDesktop.App.Forms;

public partial class PurchaseInitiationForm : Form
{
    private readonly PurchasePublishOptions _options;
    private int _nextReceiptId = 1000;
    private bool _ready;

    public PurchaseInitiationForm(PurchasePublishOptions options)
    {
        _options = options;
        InitializeComponent();
        InitializeUi();
        _ready = true;
    }

    private void InitializeUi()
    {
        textBoxHost.Text = _options.HostName;
        textBoxUser.Text = _options.UserName;
        textBoxPassword.Text = _options.Password;
        textBoxExchange.Text = _options.Exchange;
        textBoxRoutingKey.Text = _options.RoutingKey;
        textBoxWorkstation.Text = _options.WorkstationCode;
        textBoxDeviceCode.Text = _options.DeviceCode;
        numericReceiptId.Value = _nextReceiptId;

        dataGridViewItems.AutoGenerateColumns = false;
        dataGridViewItems.DataSource = new BindingList<PurchaseItemInputRow>
        {
            new() { ProductId = 1, Quantity = 2, Price = 95, CategoryId = 1 },
            new() { ProductId = 2, Quantity = 1, Price = 320, CategoryId = 2 },
            new() { ProductId = 4, Quantity = 4, Price = 120, CategoryId = 3 }
        };
        RefreshAmount();
    }

    private BindingList<PurchaseItemInputRow>? Rows => dataGridViewItems.DataSource as BindingList<PurchaseItemInputRow>;

    private void buttonFillDemo_Click(object sender, EventArgs e)
    {
        if (Rows is null) return;
        Rows.Clear();
        Rows.Add(new PurchaseItemInputRow { ProductId = 1, Quantity = 2, Price = 95, CategoryId = 1 });
        Rows.Add(new PurchaseItemInputRow { ProductId = 2, Quantity = 1, Price = 320, CategoryId = 2 });
        Rows.Add(new PurchaseItemInputRow { ProductId = 4, Quantity = 4, Price = 120, CategoryId = 3 });
        RefreshAmount();
        AppendLog("Загружен демо-чек.");
    }

    private void buttonAddRow_Click(object sender, EventArgs e)
    {
        Rows?.Add(new PurchaseItemInputRow());
    }

    private void buttonClearRows_Click(object sender, EventArgs e)
    {
        Rows?.Clear();
        RefreshAmount();
    }

    private void dataGridViewItems_CellValueChanged(object sender, DataGridViewCellEventArgs e)
    {
        if (!_ready) return;
        RefreshAmount();
    }

    private void dataGridViewItems_RowsRemoved(object sender, DataGridViewRowsRemovedEventArgs e)
    {
        if (!_ready) return;
        RefreshAmount();
    }

    private void checkBoxManualAmount_CheckedChanged(object sender, EventArgs e)
    {
        numericInitialAmount.Enabled = checkBoxManualAmount.Checked;
        RefreshAmount();
    }

    private void buttonRecalculate_Click(object sender, EventArgs e) => RefreshAmount();

    private async void buttonPublish_Click(object sender, EventArgs e)
    {
        try
        {
            var rows = Rows?
                .Where(x => x.ProductId > 0 && x.Quantity > 0 && x.Price > 0)
                .Select(x => new PurchaseEnvelopeItem(x.ProductId, x.Quantity, x.Price, x.CategoryId > 0 ? x.CategoryId : null))
                .ToList() ?? [];

            if (rows.Count == 0)
            {
                MessageBox.Show(this, "Добавьте хотя бы одну строку чека.", "Нет позиций", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var exchange = checkBoxSendToLoyalty.Checked ? textBoxExchange.Text.Trim() : textBoxErpOnlyExchange.Text.Trim();
            var routingKey = checkBoxSendToLoyalty.Checked ? textBoxRoutingKey.Text.Trim() : textBoxErpOnlyRoutingKey.Text.Trim();
            var payload = JsonSerializer.SerializeToUtf8Bytes(new
            {
                receiptId = (int)numericReceiptId.Value,
                deviceCode = textBoxDeviceCode.Text.Trim(),
                workstationCode = textBoxWorkstation.Text.Trim(),
                initialAmount = numericInitialAmount.Value,
                items = rows.Select(x => new { productId = x.ProductId, quantity = x.Quantity, price = x.Price, categoryId = x.CategoryId }).ToArray()
            });

            await PublishAsync(textBoxHost.Text.Trim(), textBoxUser.Text.Trim(), textBoxPassword.Text, exchange, routingKey, payload);

            AppendLog(checkBoxSendToLoyalty.Checked
                ? $"Покупка отправлена в очередь лояльности. Exchange={exchange}, routing={routingKey}, receiptId={numericReceiptId.Value}."
                : $"Покупка создана только в ERP без обработки лояльности. Exchange={exchange}, routing={routingKey}, receiptId={numericReceiptId.Value}.");

            _nextReceiptId++;
            numericReceiptId.Value = _nextReceiptId;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ошибка публикации", MessageBoxButtons.OK, MessageBoxIcon.Error);
            AppendLog("Ошибка публикации: " + ex.Message);
        }
    }

    private static Task PublishAsync(string host, string user, string password, string exchange, string routingKey, byte[] body)
    {
        return Task.Run(() =>
        {
            var factory = new ConnectionFactory
            {
                HostName = host,
                UserName = user,
                Password = password
            };

            using var connection = factory.CreateConnection();
            using var channel = connection.CreateModel();
            channel.ExchangeDeclare(exchange, ExchangeType.Direct, durable: true, autoDelete: false);
            var props = channel.CreateBasicProperties();
            props.Persistent = true;
            channel.BasicPublish(exchange, routingKey, props, body);
        });
    }

    private void RefreshAmount()
    {
        var total = Rows?
            .Where(x => x.ProductId > 0 && x.Quantity > 0 && x.Price > 0)
            .Sum(x => x.Quantity * x.Price) ?? 0m;

        labelCalculatedAmount.Text = $"Рассчитанная сумма: {total:0.##}";
        if (!checkBoxManualAmount.Checked)
            numericInitialAmount.Value = total <= numericInitialAmount.Maximum ? total : numericInitialAmount.Maximum;
    }

    private void AppendLog(string message)
    {
        textBoxLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }

    private sealed class PurchaseItemInputRow
    {
        public int ProductId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Price { get; set; }
        public int CategoryId { get; set; }
    }

    private sealed record PurchaseEnvelopeItem(int ProductId, decimal Quantity, decimal Price, int? CategoryId);
}

public sealed class PurchasePublishOptions
{
    public string HostName { get; set; } = "localhost";
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string Exchange { get; set; } = "erp.desktop.receipts";
    public string RoutingKey { get; set; } = "desktop.WS-TEST-01";
    public string ErpOnlyExchange { get; set; } = "erp.desktop.receipts";
    public string ErpOnlyRoutingKey { get; set; } = "desktop.WS-TEST-01";
    public string WorkstationCode { get; set; } = "WS-TEST-01";
    public string DeviceCode { get; set; } = "DESKTOP-WINFORMS";
}
