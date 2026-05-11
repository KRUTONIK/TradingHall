namespace CashDeskDesktop.App.Forms;

public sealed class ResultTextForm : Form
{
    private readonly RichTextBox _textBox = new();

    public ResultTextForm(string title, string text)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        Width = 720;
        Height = 620;
        MinimumSize = new Size(520, 420);

        BuildLayout(text);
    }

    private void BuildLayout(string text)
    {
        var panel = new Panel { Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(10) };
        var copyButton = new Button { Text = "Скопировать", Width = 130, Height = 34, Left = 10, Top = 10 };
        var closeButton = new Button { Text = "Закрыть", Width = 110, Height = 34, Left = 150, Top = 10 };

        copyButton.Click += (_, _) =>
        {
            Clipboard.SetText(_textBox.Text);
            MessageBox.Show("Текст скопирован", "Результат", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        closeButton.Click += (_, _) => Close();

        panel.Controls.AddRange([copyButton, closeButton]);

        _textBox.Dock = DockStyle.Fill;
        _textBox.ReadOnly = true;
        _textBox.Font = new Font("Consolas", 10);
        _textBox.Text = text;
        _textBox.WordWrap = false;

        Controls.Add(_textBox);
        Controls.Add(panel);
    }
}
