using System.Net.Http;
using LoyaltyDesktop.Core;

namespace LoyaltyDesktop.App.Forms;

internal static class UiErrorHelper
{
    public static string ToFriendlyMessage(Exception ex)
    {
        return ex switch
        {
            DesktopApiException apiEx => apiEx.Message,
            HttpRequestException => "Сервис временно недоступен. Проверьте, что backend запущен и доступен по настройкам приложения.",
            _ => Normalize(ex.Message)
        };
    }

    public static void ShowError(IWin32Window owner, Exception ex, string title = "Ошибка")
    {
        MessageBox.Show(owner, ToFriendlyMessage(ex), title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private static string Normalize(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Операция завершилась ошибкой.";

        var normalized = message.Replace("\r", string.Empty);
        var firstLine = normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim()
                        ?? "Операция завершилась ошибкой.";
        if (firstLine.Length > 300)
            firstLine = firstLine[..300] + "…";
        return firstLine;
    }
}
