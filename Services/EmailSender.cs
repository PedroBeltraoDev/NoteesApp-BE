using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;
using NotesApp.Api.Options;

namespace NotesApp.Api.Services;

public interface IEmailSender
{
    /// <summary>false quando não há servidor de e-mail configurado.</summary>
    bool IsAvailable { get; }

    Task SendAsync(string to, string subject, string text);
}

public class SmtpEmailSender : IEmailSender
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly EmailOptions _options;

    public SmtpEmailSender(IOptions<EmailOptions> options)
    {
        _options = options.Value;
    }

    public bool IsAvailable => !string.IsNullOrWhiteSpace(_options.Host);

    public async Task SendAsync(string to, string subject, string text)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_options.FromName, _options.From));
        message.To.Add(new MailboxAddress(null, to));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = text };

        using var timeout = new CancellationTokenSource(Timeout);
        using var client = new SmtpClient();
        await client.ConnectAsync(_options.Host, _options.Port, _options.Security, timeout.Token);

        if (!string.IsNullOrEmpty(_options.Username))
            await client.AuthenticateAsync(_options.Username, _options.Password ?? string.Empty, timeout.Token);

        await client.SendAsync(message, timeout.Token);
        await client.DisconnectAsync(true, timeout.Token);
    }
}

// Só em Development e sem SMTP configurado: escreve o e-mail no log, para testar o fluxo sem servidor nenhum
public class LogEmailSender : IEmailSender
{
    private readonly ILogger<LogEmailSender> _logger;

    public LogEmailSender(ILogger<LogEmailSender> logger)
    {
        _logger = logger;
    }

    public bool IsAvailable => true;

    public Task SendAsync(string to, string subject, string text)
    {
        _logger.LogInformation("E-mail (não enviado) para {To}: {Subject}\n{Text}", to, subject, text);
        return Task.CompletedTask;
    }
}
