namespace CashDeskDesktop.App.Forms;

public class ReceiptPrintForm : Form
{
    private readonly TextBox _textBox = new();

    public ReceiptPrintForm(string title, string text)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        Width = 650;
        Height = 720;

        _textBox.Multiline = true;
        _textBox.ReadOnly = true;
        _textBox.ScrollBars = ScrollBars.Both;
        _textBox.Font = new Font("Consolas", 10);
        _textBox.Dock = DockStyle.Fill;
        _textBox.Text = text;

        var bottomPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 50,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8)
        };

        var closeButton = new Button { Text = "Закрыть", Width = 110, Height = 32 };
        closeButton.Click += (_, _) => Close();

        var copyButton = new Button { Text = "Скопировать", Width = 120, Height = 32 };
        copyButton.Click += (_, _) =>
        {
            Clipboard.SetText(_textBox.Text);
            MessageBox.Show("Текст скопирован.", "Печать", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        bottomPanel.Controls.Add(closeButton);
        bottomPanel.Controls.Add(copyButton);
        Controls.Add(_textBox);
        Controls.Add(bottomPanel);
    }
}
