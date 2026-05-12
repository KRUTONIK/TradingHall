using System.Net;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltySmsService.InMemoryDebug;

[Route("debug/sms")]
public sealed class InMemoryDebugSmsController : ControllerBase
{
    private readonly InMemoryDebugSmsStore _store;

    public InMemoryDebugSmsController(InMemoryDebugSmsStore store)
    {
        _store = store;
    }

    [HttpGet]
    public async Task<ContentResult> Index(CancellationToken cancellationToken)
    {
        var messages = await _store.GetAllAsync(cancellationToken);
        return Content(BuildHtml(messages), "text/html; charset=utf-8");
    }

    [HttpGet("json")]
    public async Task<IActionResult> Json(CancellationToken cancellationToken)
    {
        var messages = await _store.GetAllAsync(cancellationToken);
        var groups = messages
            .GroupBy(x => x.Phone)
            .OrderByDescending(x => x.Max(message => message.CreatedAt))
            .Select(phoneGroup => new
            {
                phone = phoneGroup.Key,
                types = new[]
                {
                    new
                    {
                        type = "code",
                        title = GetTypeTitle("code"),
                        messages = phoneGroup
                            .Where(x => IsCodeType(x.Type))
                            .OrderByDescending(x => x.CreatedAt)
                            .ToArray()
                    },
                    new
                    {
                        type = "offer",
                        title = GetTypeTitle("offer"),
                        messages = phoneGroup
                            .Where(x => !IsCodeType(x.Type))
                            .OrderByDescending(x => x.CreatedAt)
                            .ToArray()
                    }
                }
            });

        return Ok(groups);
    }

    [HttpDelete]
    public async Task<IActionResult> Clear(CancellationToken cancellationToken)
    {
        await _store.ClearAsync(cancellationToken);
        return Ok(new { status = "cleared" });
    }

    private static string BuildHtml(IReadOnlyCollection<InMemoryDebugSmsMessage> messages)
    {
        var html = new System.Text.StringBuilder();
        html.Append("""
        <!doctype html>
        <html lang="ru">
        <head>
          <meta charset="utf-8">
          <title>Debug SMS</title>
          <style>
            body { margin: 24px; }
            details { margin: 8px 0 8px 24px; }
            body > details { margin-left: 0; }
            ul { margin-top: 8px; }
            li { margin-bottom: 8px; }
          </style>
        </head>
        <body>
          <h1>Debug SMS</h1>
        """);

        if (messages.Count == 0)
        {
            html.Append("<p>Сообщений пока нет.</p>");
        }

        foreach (var phoneGroup in messages
            .GroupBy(x => x.Phone)
            .OrderByDescending(x => x.Max(message => message.CreatedAt)))
        {
            html.Append($"<details><summary>{Encode(phoneGroup.Key)}</summary>");
            AppendTypeGroup(html, phoneGroup, "code");
            AppendTypeGroup(html, phoneGroup, "offer");
            html.Append("</details>");
        }

        html.Append("</body></html>");
        return html.ToString();
    }

    private static void AppendTypeGroup(
        System.Text.StringBuilder html,
        IEnumerable<InMemoryDebugSmsMessage> phoneGroup,
        string type)
    {
        var messages = phoneGroup
            .Where(x => IsTypeGroup(x.Type, type))
            .OrderByDescending(x => x.CreatedAt)
            .ToList();

        html.Append($"<details><summary>{Encode(GetTypeTitle(type))}</summary>");

        if (messages.Count == 0)
        {
            html.Append("<p>Нет сообщений.</p>");
        }
        else
        {
            html.Append("<ul>");

            foreach (var message in messages)
            {
                html.Append($"<li>{Encode(message.Text)}</li>");
            }

            html.Append("</ul>");
        }

        html.Append("</details>");
    }

    private static bool IsTypeGroup(string actualType, string expectedGroup)
    {
        return string.Equals(expectedGroup, "code", StringComparison.OrdinalIgnoreCase)
            ? IsCodeType(actualType)
            : !IsCodeType(actualType);
    }

    private static bool IsCodeType(string type)
    {
        return string.Equals(type, "code", StringComparison.OrdinalIgnoreCase)
            || type.Contains("code", StringComparison.OrdinalIgnoreCase)
            || type.Contains("код", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetTypeTitle(string type)
    {
        return string.Equals(type, "code", StringComparison.OrdinalIgnoreCase)
            ? "Коды"
            : "Предложения";
    }

    private static string Encode(string value)
    {
        return WebUtility.HtmlEncode(value);
    }
}
