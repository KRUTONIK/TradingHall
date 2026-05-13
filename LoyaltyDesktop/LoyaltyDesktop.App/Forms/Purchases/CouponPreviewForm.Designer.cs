namespace LoyaltyDesktop.App.Forms.Purchases;

partial class CouponPreviewForm
{
    private System.ComponentModel.IContainer components = null; private Label labelCode; private Label labelDescription; private Label labelExpires; private TextBox textBoxPreview;
    protected override void Dispose(bool disposing) { if (disposing && (components != null)) components.Dispose(); base.Dispose(disposing); }
    private void InitializeComponent() { labelCode = new Label(); labelDescription = new Label(); labelExpires = new Label(); textBoxPreview = new TextBox(); SuspendLayout(); Controls.Add(new Label { Text = "Код", Location = new Point(18, 18), AutoSize = true }); labelCode.Location = new Point(18, 38); labelCode.AutoSize = true; Controls.Add(labelCode); Controls.Add(new Label { Text = "Описание", Location = new Point(18, 68), AutoSize = true }); labelDescription.Location = new Point(18, 88); labelDescription.AutoSize = true; Controls.Add(labelDescription); Controls.Add(new Label { Text = "Действует до", Location = new Point(18, 118), AutoSize = true }); labelExpires.Location = new Point(18, 138); labelExpires.AutoSize = true; Controls.Add(labelExpires); textBoxPreview.Location = new Point(18, 170); textBoxPreview.Multiline = true; textBoxPreview.ReadOnly = true; textBoxPreview.Size = new Size(420, 180); Controls.Add(textBoxPreview); ClientSize = new Size(460, 370); StartPosition = FormStartPosition.CenterParent; Text = "Предпросмотр купона"; ResumeLayout(false); PerformLayout(); }
}
