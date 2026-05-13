using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record CustomerCardModel(int Id, string Phone, string Name, decimal BonusBalance);
