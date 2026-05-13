namespace LoyaltyDesktop.App.Forms.Purchases;

partial class OperationResultForm
{
    private System.ComponentModel.IContainer components = null; private Label labelResult; private Button buttonClose;
    protected override void Dispose(bool disposing) { if (disposing && (components != null)) components.Dispose(); base.Dispose(disposing); }
    private void InitializeComponent() { labelResult = new Label(); buttonClose = new Button(); SuspendLayout(); labelResult.Location = new Point(18, 20); labelResult.Size = new Size(340, 70); Controls.Add(labelResult); buttonClose.Location = new Point(18, 102); buttonClose.Size = new Size(340, 30); buttonClose.Text = "Закрыть"; buttonClose.Click += (_, __) => Close(); Controls.Add(buttonClose); ClientSize = new Size(380, 150); StartPosition = FormStartPosition.CenterParent; Text = "Результат"; ResumeLayout(false); }
}
