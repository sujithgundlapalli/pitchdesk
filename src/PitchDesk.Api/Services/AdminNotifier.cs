using System.Net;
using Microsoft.Extensions.Options;
using PitchDesk.Api.Options;

namespace PitchDesk.Api.Services;

public interface IAdminNotifier
{
    Task NotifyAccessRequestAsync(string email, string? note, CancellationToken ct = default);
}

/// <summary>
/// Sends the "someone wants in" mail from the admin mailbox to itself, using the
/// Gmail App Password from configuration.
/// </summary>
public sealed class AdminNotifier(
    IEmailSender sender,
    IOptions<AdminMailOptions> options,
    ILogger<AdminNotifier> logger) : IAdminNotifier
{
    public async Task NotifyAccessRequestAsync(string email, string? note, CancellationToken ct = default)
    {
        var config = options.Value;

        if (!config.Enabled)
        {
            logger.LogWarning(
                "Access request from {Email} was queued but no admin mailbox is configured, so no email was sent.",
                email);
            return;
        }

        var safeEmail = WebUtility.HtmlEncode(email);
        var safeNote = string.IsNullOrWhiteSpace(note)
            ? "<em>No note provided.</em>"
            : WebUtility.HtmlEncode(note).Replace("\n", "<br>");

        var body = $"""
            <p><strong>{safeEmail}</strong> has requested access to PitchDesk.</p>
            <p>{safeNote}</p>
            <hr>
            <p style="color:#666;font-size:13px">
              To approve: create the account in the Entra External ID tenant
              (SETUP.md §5), hand over the password out of band, then mark the
              request approved in PitchDesk under Admin → Access requests.
            </p>
            """;

        var message = new OutgoingEmail(
            FromAddress: config.NormalizedAddress,
            FromDisplayName: "PitchDesk",
            To: [config.NormalizedAddress],
            Cc: [],
            Bcc: [],
            Subject: $"PitchDesk access request — {email}",
            BodyHtml: body,
            Attachment: null);

        var credentials = new SmtpCredentials(
            config.Host, config.Port, true, config.NormalizedAddress, config.NormalizedAppPassword);

        try
        {
            await sender.SendAsync(credentials, message, ct);
        }
        catch (MailKit.Security.AuthenticationException ex)
        {
            // Overwhelmingly the most common failure here, and the generic message sends
            // people looking in the wrong place.
            logger.LogError(ex,
                "Gmail rejected the admin mailbox credentials for {Address}. Check that " +
                "AdminMail__AppPassword is a 16-character App Password for that exact account " +
                "and that 2-Step Verification is still on. The access request from {Email} was " +
                "still saved and is visible under Admin -> Access requests.",
                config.NormalizedAddress, email);
        }
        catch (Exception ex)
        {
            // A failed notification must never fail the visitor's request - the row is
            // already queued and visible in the Admin screen.
            logger.LogError(ex, "Could not email the admin about the access request from {Email}", email);
        }
    }
}
