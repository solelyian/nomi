using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Nomi.Server.Email;

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default);
}

/// OCI Email Delivery (ou tout relais SMTP) en STARTTLS — identifiants dans Email:Smtp:*.
public class SmtpEmailSender(IConfiguration configuration) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        var section = configuration.GetSection("Email:Smtp");
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(configuration["Email:From"] ?? throw new InvalidOperationException("Email:From manquant.")));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };

        using var client = new SmtpClient();
        await client.ConnectAsync(section["Host"]!, section.GetValue("Port", 587), SecureSocketOptions.StartTls, cancellationToken);
        if (!string.IsNullOrEmpty(section["Username"]))
            await client.AuthenticateAsync(section["Username"]!, section["Password"] ?? "", cancellationToken);
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}

/// Développement uniquement : le message va dans les journaux au lieu d'une boîte mail.
public class LogEmailSender(ILogger<LogEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Email de développement pour {To} : {Subject}\n{Body}", to, subject, body);
        return Task.CompletedTask;
    }
}
