using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using PitchDesk.Api.Domain;

namespace PitchDesk.Api.Services;

public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

public sealed record OutgoingEmail(
    string FromAddress,
    string FromDisplayName,
    IReadOnlyList<string> To,
    IReadOnlyList<string> Cc,
    IReadOnlyList<string> Bcc,
    string Subject,
    string BodyHtml,
    EmailAttachment? Attachment);

public sealed record SmtpCredentials(string Host, int Port, bool UseStartTls, string Username, string Password);

public interface IEmailSender
{
    Task SendAsync(SmtpCredentials credentials, OutgoingEmail email, CancellationToken ct = default);
    Task VerifyAsync(SmtpCredentials credentials, CancellationToken ct = default);
}

public sealed class MailKitEmailSender(
    ILogger<MailKitEmailSender> logger,
    IPlainTextConverter plainText) : IEmailSender
{
    public async Task SendAsync(SmtpCredentials credentials, OutgoingEmail email, CancellationToken ct = default)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(email.FromDisplayName, email.FromAddress));

        foreach (var to in email.To) message.To.Add(MailboxAddress.Parse(to));
        foreach (var cc in email.Cc) message.Cc.Add(MailboxAddress.Parse(cc));
        foreach (var bcc in email.Bcc) message.Bcc.Add(MailboxAddress.Parse(bcc));

        message.Subject = email.Subject;

        // multipart/alternative, text part first. An HTML-only message picks up
        // SpamAssassin's MIME_HTML_ONLY penalty (+0.7) before anyone reads a word of it.
        var builder = new BodyBuilder
        {
            HtmlBody = email.BodyHtml,
            TextBody = plainText.FromHtml(email.BodyHtml)
        };

        if (email.Attachment is { } attachment)
        {
            builder.Attachments.Add(
                attachment.FileName,
                attachment.Content,
                ContentType.Parse(attachment.ContentType));
        }

        message.Body = builder.ToMessageBody();

        using var client = new SmtpClient();
        await ConnectAndAuthenticateAsync(client, credentials, ct);
        await client.SendAsync(message, ct);
        await client.DisconnectAsync(true, ct);

        logger.LogInformation(
            "Sent message from {From} to {Count} recipient(s)",
            email.FromAddress,
            email.To.Count + email.Cc.Count + email.Bcc.Count);
    }

    public async Task VerifyAsync(SmtpCredentials credentials, CancellationToken ct = default)
    {
        using var client = new SmtpClient();
        await ConnectAndAuthenticateAsync(client, credentials, ct);
        await client.DisconnectAsync(true, ct);
    }

    private static async Task ConnectAndAuthenticateAsync(
        SmtpClient client, SmtpCredentials credentials, CancellationToken ct)
    {
        var socketOptions = credentials.UseStartTls
            ? SecureSocketOptions.StartTls
            : SecureSocketOptions.Auto;

        client.Timeout = 30_000;
        await client.ConnectAsync(credentials.Host, credentials.Port, socketOptions, ct);
        await client.AuthenticateAsync(credentials.Username, credentials.Password, ct);
    }
}
