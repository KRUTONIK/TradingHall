using Microsoft.AspNetCore.Mvc;
using CashDeskEmailService.Api.Services;
using CashDeskEmailService.Api.Storage;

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
builder.Services.AddSingleton<IEmailSender, FakeEmailSender>();
builder.Services.AddSingleton<ICashDeskEmailService, global::CashDeskEmailService.Api.Services.CashDeskEmailService>();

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

public partial class Program
{
}
