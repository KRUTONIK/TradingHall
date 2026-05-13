using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record TerminalInfoModel(string? CustomerName, string? CustomerPhone, decimal BonusBalance, string Message);
