using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MimeKit.Utils;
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
    EmailAttachment? Attachment,
    // Threading. Set on a follow-up so it lands inside the existing conversation
    // rather than beside it as a fresh cold email.
    string? InReplyTo = null,
    IReadOnlyList<string>? References = null);

public sealed record SmtpCredentials(string Host, int Port, bool UseStartTls, string Username, string Password);

/// <summary>Per-message result of a batch. A failure never aborts the rest of the batch.</summary>
public sealed record SendOutcome(OutgoingEmail Email, bool Succeeded, string? Error, string? MessageId);

public interface IEmailSender
{
    Task SendAsync(SmtpCredentials credentials, OutgoingEmail email, CancellationToken ct = default);

    /// <summary>
    /// Sends each message separately over a single SMTP connection, pausing a randomised
    /// interval between them.
    /// </summary>
    Task<IReadOnlyList<SendOutcome>> SendManyAsync(
        SmtpCredentials credentials,
        IReadOnlyList<OutgoingEmail> messages,
        TimeSpan minDelay,
        TimeSpan maxDelay,
        CancellationToken ct = default);

    Task VerifyAsync(SmtpCredentials credentials, CancellationToken ct = default);
}

public sealed class MailKitEmailSender(
    ILogger<MailKitEmailSender> logger,
    IPlainTextConverter plainText) : IEmailSender
{
    private const string BaseBodyStyle =
        "font-family: Arial, Helvetica, sans-serif; font-size: 14px; line-height: 1.5; color: #202124;";

    public async Task SendAsync(SmtpCredentials credentials, OutgoingEmail email, CancellationToken ct = default)
    {
        using var client = new SmtpClient();
        await ConnectAndAuthenticateAsync(client, credentials, ct);
        await client.SendAsync(Build(email), ct);
        await client.DisconnectAsync(true, ct);

        logger.LogInformation(
            "Sent message from {From} to {Count} recipient(s)",
            email.FromAddress,
            email.To.Count + email.Cc.Count + email.Bcc.Count);
    }

    private MimeMessage Build(OutgoingEmail email)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(email.FromDisplayName, email.FromAddress));

        foreach (var to in email.To) message.To.Add(MailboxAddress.Parse(to));
        foreach (var cc in email.Cc) message.Cc.Add(MailboxAddress.Parse(cc));
        foreach (var bcc in email.Bcc) message.Bcc.Add(MailboxAddress.Parse(bcc));

        message.Subject = email.Subject;

        // Left alone, MimeKit derives the Message-ID from the machine's hostname - inside a
        // container that is a meaningless string with no relation to the sending domain,
        // which is a signal in itself. Anchor it to the sender's own domain instead.
        var atIndex = email.FromAddress.LastIndexOf('@');
        if (atIndex > 0 && atIndex < email.FromAddress.Length - 1)
        {
            message.MessageId = MimeUtils.GenerateMessageId(email.FromAddress[(atIndex + 1)..]);
        }

        if (!string.IsNullOrWhiteSpace(email.InReplyTo)) message.InReplyTo = email.InReplyTo;

        if (email.References is { Count: > 0 })
        {
            foreach (var reference in email.References) message.References.Add(reference);
        }

        // multipart/alternative, text part first. An HTML-only message picks up
        // SpamAssassin's MIME_HTML_ONLY penalty (+0.7) before anyone reads a word of it.
        var builder = new BodyBuilder
        {
            // Without an explicit base, every client picks its own size and family, so the
            // editor can never be an honest preview. This matches .ProseMirror in styles.css.
            HtmlBody = $"<div style=\"{BaseBodyStyle}\">{email.BodyHtml}</div>",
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
        return message;
    }

    public async Task<IReadOnlyList<SendOutcome>> SendManyAsync(
        SmtpCredentials credentials,
        IReadOnlyList<OutgoingEmail> messages,
        TimeSpan minDelay,
        TimeSpan maxDelay,
        CancellationToken ct = default)
    {
        var outcomes = new List<SendOutcome>(messages.Count);

        // One connection for the whole batch. Reconnecting and re-authenticating per
        // message is slow and looks worse to the provider than a single session.
        using var client = new SmtpClient();
        await ConnectAndAuthenticateAsync(client, credentials, ct);

        try
        {
            for (var index = 0; index < messages.Count; index++)
            {
                ct.ThrowIfCancellationRequested();

                if (index > 0)
                {
                    // Jittered, so a batch does not leave as an evenly spaced machine-gun burst.
                    var span = maxDelay - minDelay;
                    var delay = minDelay + TimeSpan.FromMilliseconds(
                        Random.Shared.NextDouble() * Math.Max(0, span.TotalMilliseconds));

                    await Task.Delay(delay, ct);
                }

                var email = messages[index];
                var message = Build(email);

                try
                {
                    await client.SendAsync(message, ct);

                    // Kept so a later follow-up can thread against it.
                    outcomes.Add(new SendOutcome(email, true, null, message.MessageId));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // One bad address must not cost the rest of the batch.
                    logger.LogWarning(ex, "Send failed for {Recipient}", email.To.FirstOrDefault());
                    outcomes.Add(new SendOutcome(email, false, ex.Message, null));
                }
            }
        }
        finally
        {
            if (client.IsConnected) await client.DisconnectAsync(true, CancellationToken.None);
        }

        logger.LogInformation(
            "Batch from {From}: {Sent} sent, {Failed} failed",
            credentials.Username,
            outcomes.Count(o => o.Succeeded),
            outcomes.Count(o => !o.Succeeded));

        return outcomes;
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
