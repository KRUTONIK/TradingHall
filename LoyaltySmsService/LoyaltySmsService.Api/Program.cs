using System.Collections.Concurrent;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
{
    configuration.ReadFrom.Configuration(context.Configuration)
        .WriteTo.Console();
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "SMS Gateway API", Version = "v1" });
});
builder.Services.AddControllers();
builder.Services.AddSingleton<SmsMessageStore>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/health/live", () => Results.Ok(new { status = "Alive" }));
app.MapGet("/health/ready", () => Results.Ok(new { status = "Ready" }));
app.MapControllers();

app.Run();

public sealed class SmsMessageStore
{
    private readonly ConcurrentQueue<SmsMessage> _messages = new();

    public void Add(SmsMessage message) => _messages.Enqueue(message);

    public IReadOnlyCollection<SmsMessage> GetAll() => _messages.ToArray();

    public void Clear()
    {
        while (_messages.TryDequeue(out _))
        {
        }
    }
}

public sealed record SmsMessage(DateTime CreatedAt, string Phone, string Type, string Text, string? Code);

[ApiController]
[Route("api/messages")]
public sealed class MessagesController : ControllerBase
{
    private readonly SmsMessageStore _store;
    private readonly ILogger<MessagesController> _logger;

    public MessagesController(SmsMessageStore store, ILogger<MessagesController> logger)
    {
        _store = store;
        _logger = logger;
    }

    [HttpPost("send-code")]
    public IActionResult SendCode([FromBody] SendCodeRequest request)
    {
        var message = $"SMS CODE -> {request.Phone}: [{request.Purpose}] код {request.Code}";
        _logger.LogInformation(message);
        Console.WriteLine(message);

        _store.Add(new SmsMessage(DateTime.UtcNow, request.Phone, "code", message, request.Code));
        return Ok(new { status = "sent", phone = request.Phone, type = "code" });
    }

    [HttpPost("send-text")]
    public IActionResult SendText([FromBody] SendTextRequest request)
    {
        var message = $"SMS TEXT -> {request.Phone}: {request.Text}";
        _logger.LogInformation(message);
        Console.WriteLine(message);

        _store.Add(new SmsMessage(DateTime.UtcNow, request.Phone, request.Type, request.Text, null));
        return Ok(new { status = "sent", phone = request.Phone, type = request.Type });
    }

    [HttpGet("history")]
    public IActionResult History() => Ok(_store.GetAll());

    [HttpDelete("history")]
    public IActionResult Clear()
    {
        _store.Clear();
        return Ok(new { status = "cleared" });
    }
}

public sealed record SendCodeRequest(string Phone, string Purpose, string Code);
public sealed record SendTextRequest(string Phone, string Type, string Text);

public partial class Program;
