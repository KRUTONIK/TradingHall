using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Helpers;

internal static class AssertHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string GetError(IActionResult result)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        return ReadStringProperty(objectResult.Value, "error");
    }

    public static string GetMessage(IActionResult result)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        return ReadStringProperty(objectResult.Value, "message");
    }

    public static string GetDetails(IActionResult result)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        return ReadStringProperty(objectResult.Value, "details");
    }

    public static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        return await ReadStringPropertyAsync(response, "error");
    }

    public static async Task<string> ReadMessageAsync(HttpResponseMessage response)
    {
        return await ReadStringPropertyAsync(response, "message");
    }

    public static async Task<T> ReadJsonAsync<T>(HttpResponseMessage response)
    {
        var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions);
        Assert.NotNull(value);
        return value;
    }

    private static string ReadStringProperty(object? value, string propertyName)
    {
        Assert.NotNull(value);

        var property = value.GetType().GetProperty(
            propertyName,
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);

        Assert.NotNull(property);
        var raw = property.GetValue(value)?.ToString();
        Assert.False(string.IsNullOrWhiteSpace(raw), $"В ответе нет текста ошибки '{propertyName}'");
        return raw!;
    }

    private static async Task<string> ReadStringPropertyAsync(HttpResponseMessage response, string propertyName)
    {
        var content = await response.Content.ReadAsStringAsync();
        Assert.False(string.IsNullOrWhiteSpace(content), "Ответ API пустой");

        using var document = JsonDocument.Parse(content);
        Assert.True(
            document.RootElement.TryGetProperty(propertyName, out var property),
            $"В JSON нет поля '{propertyName}'");

        var value = property.GetString();
        Assert.False(string.IsNullOrWhiteSpace(value), $"Поле '{propertyName}' пустое");
        return value!;
    }
}
