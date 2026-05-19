using CashDeskEmailService.Api.Services;
using CashDeskEmailService.Api.Storage;
using Microsoft.AspNetCore.Mvc;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddControllers();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = _ =>
        new BadRequestObjectResult(new { error = "Некорректный запрос" });
});

builder.Services.AddSingleton<IEmailReceiptStorage, InMemoryEmailReceiptStorage>();
builder.Services.Configure<EmailOptions>(options =>
{
    builder.Configuration.GetSection("Email").Bind(options);
    ConfigureEmailEnvironment(builder.Configuration, options);
});
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<IReceiptPdfBuilder, ReceiptPdfBuilder>();
builder.Services.AddSingleton<IInvoicePdfBuilder, InvoicePdfBuilder>();
builder.Services.AddSingleton<ICashDeskEmailService, global::CashDeskEmailService.Api.Services.CashDeskEmailService>();

QuestPDF.Settings.License = LicenseType.Community;

var app = builder.Build();

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception)
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { error = "Произошла ошибка при отправке email" });
    }
});

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/health/live", () => Results.Ok(new { status = "Alive" }));
app.MapGet("/health/ready", () => Results.Ok(new { status = "Ready" }));
app.MapControllers();

app.Run();

static void ConfigureEmailEnvironment(IConfiguration configuration, EmailOptions options)
{
    SetString("EMAIL_SMTP_HOST", value => options.SmtpHost = value);
    SetString("EMAIL_SECURE_SOCKET_OPTION", value => options.SecureSocketOption = value);
    SetString("EMAIL_USERNAME", value => options.UserName = value);
    SetString("EMAIL_PASSWORD", value => options.Password = value);
    SetString("EMAIL_FROM_EMAIL", value => options.FromEmail = value);
    SetString("EMAIL_FROM_NAME", value => options.FromName = value);

    SetBool("EMAIL_ENABLED", value => options.Enabled = value);
    SetBool("EMAIL_USE_SSL", value => options.UseSsl = value);
    SetInt("EMAIL_SMTP_PORT", value => options.SmtpPort = value);
    SetInt("EMAIL_TIMEOUT_SECONDS", value => options.TimeoutSeconds = value);

    void SetString(string key, Action<string> assign)
    {
        var value = configuration[key];
        if (!string.IsNullOrWhiteSpace(value))
        {
            assign(value);
        }
    }

    void SetBool(string key, Action<bool> assign)
    {
        if (bool.TryParse(configuration[key], out var value))
        {
            assign(value);
        }
    }

    void SetInt(string key, Action<int> assign)
    {
        if (int.TryParse(configuration[key], out var value))
        {
            assign(value);
        }
    }
}

public partial class Program
{
}
