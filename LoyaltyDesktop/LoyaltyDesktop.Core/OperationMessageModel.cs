using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record OperationMessageModel(string Status, string? Target, int ExpiresInSeconds = 0);
