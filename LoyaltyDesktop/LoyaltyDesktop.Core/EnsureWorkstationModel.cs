using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record EnsureWorkstationModel(string WorkstationCode, string QueueName, bool IsReady);
