using LoyaltyDesktop.Core;

namespace LoyaltyDesktop.App.Forms;

public partial class OperationResultForm : Form
{
    public OperationResultForm() => InitializeComponent();
    public void ShowSuccess(string message) { labelResult.Text = message; labelResult.ForeColor = Color.DarkGreen; ShowDialog(); }
    public void ShowError(string message) { labelResult.Text = message; labelResult.ForeColor = Color.DarkRed; ShowDialog(); }
}
