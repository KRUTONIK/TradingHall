using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record ProductReferenceModel(int Id, string Name, int CategoryId, decimal Price);
