using CashDeskEmailService.Api.Models;

namespace CashDeskEmailService.Api.Services;

public sealed class FakeEmailSender : IEmailSender
{
    private readonly ILogger<FakeEmailSender> _logger;

    public FakeEmailSender(ILogger<FakeEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (message.To.Contains("fail", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Не получилось отправить письмо через заглушку");
        }

        _logger.LogInformation(
            "Заглушка email: чек отправлен на {Email}. Тема: {Subject}",
            message.To,
            message.Subject);

        Console.WriteLine($"Заглушка email: чек отправлен на {message.To}");
        return Task.CompletedTask;
    }
}
