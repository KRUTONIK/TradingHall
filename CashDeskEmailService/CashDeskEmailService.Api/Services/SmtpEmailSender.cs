using System.IO;
using System.Net.Sockets;
using CashDeskEmailService.Api.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace CashDeskEmailService.Api.Services;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<EmailSendResult> SendAsync(
        EmailMessage emailMessage,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateOptions();
        if (validationError is not null)
        {
            return new EmailSendResult(false, validationError);
        }

        if (!TryResolveSecureSocketOptions(out var secureSocketOptions))
        {
            _logger.LogWarning(
                "Некорректный SecureSocketOption для SMTP: {SecureSocketOption}",
                _options.SecureSocketOption);
            return new EmailSendResult(false, "SMTP не настроен");
        }

        var attachmentError = ValidateAttachments(emailMessage.Attachments);
        if (attachmentError is not null)
        {
            return new EmailSendResult(false, attachmentError);
        }

        var host = (_options.SmtpHost ?? string.Empty).Trim();
        var userName = (_options.UserName ?? string.Empty).Trim();
        var fromEmail = (_options.FromEmail ?? string.Empty).Trim();

        var mimeMessage = new MimeMessage();
        mimeMessage.From.Add(new MailboxAddress(GetFromName(), fromEmail));
        mimeMessage.To.Add(MailboxAddress.Parse(emailMessage.To));
        mimeMessage.Subject = emailMessage.Subject;

        var bodyBuilder = new BodyBuilder
        {
            HtmlBody = emailMessage.HtmlBody,
            TextBody = emailMessage.TextBody
        };

        foreach (var attachment in emailMessage.Attachments)
        {
            bodyBuilder.Attachments.Add(
                attachment.FileName,
                attachment.ContentBytes,
                ContentType.Parse(attachment.ContentType));
        }

        mimeMessage.Body = bodyBuilder.ToMessageBody();

        using var client = new SmtpClient
        {
            Timeout = Math.Max(1, _options.TimeoutSeconds) * 1000
        };

        _logger.LogInformation(
            "Отправляем документ по email: to={To}, host={Host}, port={Port}, secureSocketOption={SecureSocketOption}, username={UserName}, from={From}, attachments={AttachmentCount}",
            emailMessage.To,
            host,
            _options.SmtpPort,
            secureSocketOptions,
            userName,
            fromEmail,
            emailMessage.Attachments.Count);

        try
        {
            try
            {
                await client.ConnectAsync(host, _options.SmtpPort, secureSocketOptions, cancellationToken);
            }
            catch (Exception ex) when (IsSmtpConnectException(ex))
            {
                _logger.LogWarning(
                    ex,
                    "Не удалось подключиться к SMTP-серверу: host={Host}, port={Port}, secureSocketOption={SecureSocketOption}, username={UserName}, from={From}, to={To}",
                    host,
                    _options.SmtpPort,
                    secureSocketOptions,
                    userName,
                    fromEmail,
                    emailMessage.To);
                return new EmailSendResult(false, "Не удалось подключиться к SMTP-серверу");
            }

            await client.AuthenticateAsync(userName, _options.Password, cancellationToken);
            await client.SendAsync(mimeMessage, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            _logger.LogInformation("Документ отправлен на email {Email}", emailMessage.To);
            return new EmailSendResult(true);
        }
        catch (AuthenticationException ex)
        {
            _logger.LogWarning(
                ex,
                "SMTP авторизация не прошла для username={UserName}, from={From}, to={To}",
                userName,
                fromEmail,
                emailMessage.To);
            return new EmailSendResult(false, "SMTP авторизация не прошла. Проверьте email и пароль приложения");
        }
        catch (SmtpCommandException ex) when (IsAuthenticationStatusCode(ex.StatusCode))
        {
            _logger.LogWarning(
                ex,
                "SMTP авторизация не прошла для username={UserName}, from={From}, to={To}",
                userName,
                fromEmail,
                emailMessage.To);
            return new EmailSendResult(false, "SMTP авторизация не прошла. Проверьте email и пароль приложения");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось отправить письмо на {Email}", emailMessage.To);
            return new EmailSendResult(false, "Не удалось отправить документ");
        }
        finally
        {
            if (client.IsConnected)
            {
                await DisconnectQuietlyAsync(client, cancellationToken);
            }
        }
    }

    private static string? ValidateAttachments(IReadOnlyCollection<EmailAttachment> attachments)
    {
        if (attachments.Count == 0)
        {
            return "PDF-документ не сформирован";
        }

        foreach (var attachment in attachments)
        {
            if (!string.Equals(attachment.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            {
                return "PDF-документ не сформирован";
            }

            if (attachment.ContentBytes.Length == 0)
            {
                return "PDF-документ не сформирован";
            }
        }

        return null;
    }

    private string? ValidateOptions()
    {
        if (!_options.Enabled)
        {
            return "SMTP не настроен";
        }

        var host = (_options.SmtpHost ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(host)
            || string.IsNullOrWhiteSpace(_options.UserName)
            || string.IsNullOrWhiteSpace(_options.Password)
            || string.IsNullOrWhiteSpace(_options.FromEmail))
        {
            return "SMTP не настроен";
        }

        if (host.StartsWith("smtp://", StringComparison.OrdinalIgnoreCase)
            || host.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || host.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return "SMTP не настроен";
        }

        if (_options.SmtpPort <= 0)
        {
            return "SMTP не настроен";
        }

        return null;
    }

    private bool TryResolveSecureSocketOptions(out SecureSocketOptions secureSocketOptions)
    {
        var configuredOption = (_options.SecureSocketOption ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(configuredOption))
        {
            return TryParseSecureSocketOptions(configuredOption, out secureSocketOptions);
        }

        secureSocketOptions = _options.SmtpPort switch
        {
            465 when _options.UseSsl => SecureSocketOptions.SslOnConnect,
            25 when !_options.UseSsl => SecureSocketOptions.StartTlsWhenAvailable,
            _ when _options.UseSsl => SecureSocketOptions.StartTls,
            _ => SecureSocketOptions.None
        };

        return true;
    }

    private static bool TryParseSecureSocketOptions(
        string value,
        out SecureSocketOptions secureSocketOptions)
    {
        if (Enum.TryParse(value, ignoreCase: true, out SecureSocketOptions parsed)
            && parsed is SecureSocketOptions.StartTls
                or SecureSocketOptions.SslOnConnect
                or SecureSocketOptions.StartTlsWhenAvailable
                or SecureSocketOptions.None)
        {
            secureSocketOptions = parsed;
            return true;
        }

        secureSocketOptions = SecureSocketOptions.None;
        return false;
    }

    private static bool IsSmtpConnectException(Exception ex)
    {
        return ex is SmtpProtocolException
            or IOException
            or SocketException
            or TimeoutException
            or SslHandshakeException;
    }

    private static bool IsAuthenticationStatusCode(SmtpStatusCode statusCode)
    {
        return statusCode is SmtpStatusCode.AuthenticationInvalidCredentials
            or SmtpStatusCode.AuthenticationRequired
            or SmtpStatusCode.AuthenticationMechanismTooWeak
            or SmtpStatusCode.EncryptionRequiredForAuthenticationMechanism
            or SmtpStatusCode.TemporaryAuthenticationFailure;
    }

    private async Task DisconnectQuietlyAsync(SmtpClient client, CancellationToken cancellationToken)
    {
        try
        {
            await client.DisconnectAsync(false, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Не удалось закрыть SMTP-соединение");
        }
    }

    private string GetFromName()
    {
        return string.IsNullOrWhiteSpace(_options.FromName)
            ? "CashDesk"
            : _options.FromName.Trim();
    }
}
