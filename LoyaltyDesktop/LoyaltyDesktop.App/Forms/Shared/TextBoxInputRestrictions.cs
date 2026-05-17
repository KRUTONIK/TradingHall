namespace LoyaltyDesktop.App.Forms.Shared;

public static class TextBoxInputRestrictions
{
    public static void ApplyRussianPhoneMask(TextBox textBox)
    {
        textBox.MaxLength = 12;
        textBox.PlaceholderText = "+79990001122";
        textBox.KeyPress += RussianPhone_KeyPress;
        textBox.Leave += RussianPhone_Leave;
    }

    public static void ApplySixDigitCodeMask(TextBox textBox)
    {
        textBox.MaxLength = 6;
        textBox.KeyPress += DigitsOnly_KeyPress;
    }

    private static void RussianPhone_KeyPress(object? sender, KeyPressEventArgs e)
    {
        if (char.IsControl(e.KeyChar))
        {
            return;
        }

        if (sender is not TextBox textBox)
        {
            e.Handled = true;
            return;
        }

        if (e.KeyChar == '+')
        {
            e.Handled = textBox.SelectionStart != 0 || textBox.Text.Contains('+');
            return;
        }

        e.Handled = !char.IsDigit(e.KeyChar);
    }

    private static void RussianPhone_Leave(object? sender, EventArgs e)
    {
        if (sender is TextBox textBox)
        {
            textBox.Text = textBox.Text.Trim();
        }
    }

    private static void DigitsOnly_KeyPress(object? sender, KeyPressEventArgs e)
    {
        if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
        {
            e.Handled = true;
        }
    }
}
