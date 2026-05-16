using LoyaltySmsService.Abstractions;
using LoyaltySmsService.Api.Services;
using LoyaltySmsService.Api.Storage;
using LoyaltySmsService.InMemoryDebug;
using LoyaltySmsService.TextBee;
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
builder.Services.AddControllers()
    .AddApplicationPart(typeof(InMemoryDebugSmsController).Assembly);
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = _ =>
        new BadRequestObjectResult(new { error = "Некорректный запрос" });
});

builder.Services.AddSingleton<InMemoryDebugSmsStore>();
builder.Services.AddSingleton<ISmsProvider, InMemoryDebugSmsProvider>();

// Для реальной отправки через TextBee замените две строки выше на эту регистрацию:
// builder.Services.AddSingleton<ISmsProvider>(_ =>
//     TextBeeSmsProvider.FromSettingsFile(new HttpClient()));

builder.Services.AddSingleton<InMemorySmsMessageStore>();
builder.Services.AddSingleton<LoyaltySmsMessageService>();

var app = builder.Build();

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "SMS service request failed");
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { error = "Произошла ошибка при отправке сообщения" });
    }
});

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/health/live", () => Results.Ok(new { status = "Alive" }));
app.MapGet("/health/ready", () => Results.Ok(new { status = "Ready" }));
app.MapControllers();

app.Run();

public partial class Program
{
}
