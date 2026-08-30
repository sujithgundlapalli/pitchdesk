using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PitchDesk.Api.Contracts;
using PitchDesk.Api.Data;
using PitchDesk.Api.Domain;
using PitchDesk.Api.Options;
using PitchDesk.Api.Security;
using PitchDesk.Api.Services;

namespace PitchDesk.Api.Endpoints;

public static class SendEndpoints
{
    public static void MapSendEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/send").RequireAuthorization();

        // Runs as the user types recipients: validates addresses, flags people they
        // already contacted, and shows how close they are to the daily cap.
        group.MapPost("/preflight", async (
            SendPreflightRequest request, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, IOptions<SendOptions> sendOptions, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);
            var options = sendOptions.Value;

            var to = AddressList.Parse(request.To);
            var cc = AddressList.Parse(request.Cc);
            var bcc = AddressList.Parse(request.Bcc);

            var all = to.Valid.Concat(cc.Valid).Concat(bcc.Valid)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            var invalid = to.Invalid.Concat(cc.Invalid).Concat(bcc.Invalid)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            var since = DateTime.UtcNow.AddDays(-options.DuplicateLookbackDays);

            // Recipient lists are stored as one string, so pull the recent window back
            // and match in memory. At a few hundred rows this is cheaper than anything clever.
            var recent = await db.SentEmails
                .Where(s => s.UserId == me.User.Id && s.SentUtc >= since && s.Status == SendStatus.Sent)
                .OrderByDescending(s => s.SentUtc)
                .Select(s => new { s.SentUtc, s.ProfileName, s.ToAddresses, s.CcAddresses, s.BccAddresses })
                .Take(1000)
                .ToListAsync(ct);

            var duplicates = new List<DuplicateHit>();
            foreach (var address in all)
            {
                var hit = recent.FirstOrDefault(r =>
                    AddressList.ContainsAddress(r.ToAddresses, address) ||
                    AddressList.ContainsAddress(r.CcAddresses, address) ||
                    AddressList.ContainsAddress(r.BccAddresses, address));

                if (hit is not null)
                    duplicates.Add(new DuplicateHit(address, hit.SentUtc, hit.ProfileName));
            }

            var dayAgo = DateTime.UtcNow.AddHours(-24);
            var sentToday = await db.SentEmails
                .Where(s => s.EmailAccountId == request.EmailAccountId
                            && s.UserId == me.User.Id
                            && s.SentUtc >= dayAgo
                            && s.Status == SendStatus.Sent)
                .SumAsync(s => (int?)s.RecipientCount, ct) ?? 0;

            return Results.Ok(new SendPreflightResponse(
                all, invalid, duplicates, all.Count, sentToday,
                options.DailyRecipientCap,
                sentToday + all.Count > options.DailyRecipientCap));
        });

        group.MapPost("", async (
            SendRequest request, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db,
            ICredentialProtector protector, IEmailSender sender, IBodySanitizer sanitizer,
            IOptions<SendOptions> sendOptions, ILoggerFactory loggerFactory, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);
            var logger = loggerFactory.CreateLogger("PitchDesk.Send");
            var options = sendOptions.Value;

            var account = await db.EmailAccounts
                .FirstOrDefaultAsync(a => a.Id == request.EmailAccountId && a.UserId == me.User.Id, ct);
            if (account is null)
                return Results.ValidationProblem(ProfileEndpoints.Problem("emailAccountId", "Pick a sender address."));

            var profile = await db.Profiles
                .Include(p => p.Resume)
                .FirstOrDefaultAsync(p => p.Id == request.ProfileId && p.UserId == me.User.Id, ct);
            if (profile is null)
                return Results.ValidationProblem(ProfileEndpoints.Problem("profileId", "Pick a profile."));

            Template? template = null;
            if (request.TemplateId is { } templateId)
            {
                template = await db.Templates
                    .FirstOrDefaultAsync(t => t.Id == templateId && t.ProfileId == profile.Id, ct);
            }

            var to = AddressList.Parse(request.To);
            var cc = AddressList.Parse(request.Cc);
            var bcc = AddressList.Parse(request.Bcc);

            if (to.Valid.Count == 0)
                return Results.ValidationProblem(ProfileEndpoints.Problem("to", "Add at least one valid address in TO."));

            var badOnes = to.Invalid.Concat(cc.Invalid).Concat(bcc.Invalid).ToList();
            if (badOnes.Count > 0)
                return Results.ValidationProblem(ProfileEndpoints.Problem("to",
                    $"These do not look like email addresses: {string.Join(", ", badOnes)}"));

            if (string.IsNullOrWhiteSpace(request.Subject))
                return Results.ValidationProblem(ProfileEndpoints.Problem("subject", "The subject cannot be empty."));

            var body = sanitizer.Clean(request.BodyHtml);
            if (string.IsNullOrWhiteSpace(body))
                return Results.ValidationProblem(ProfileEndpoints.Problem("bodyHtml", "The body cannot be empty."));

            // CC and BCC should not repeat anyone already in TO.
            var toSet = new HashSet<string>(to.Valid, StringComparer.OrdinalIgnoreCase);
            var ccList = cc.Valid.Where(x => !toSet.Contains(x)).ToList();
            var ccSet = new HashSet<string>(ccList, StringComparer.OrdinalIgnoreCase);
            var bccList = bcc.Valid.Where(x => !toSet.Contains(x) && !ccSet.Contains(x)).ToList();

            var recipientCount = to.Valid.Count + ccList.Count + bccList.Count;

            var dayAgo = DateTime.UtcNow.AddHours(-24);
            var sentToday = await db.SentEmails
                .Where(s => s.EmailAccountId == account.Id && s.SentUtc >= dayAgo && s.Status == SendStatus.Sent)
                .SumAsync(s => (int?)s.RecipientCount, ct) ?? 0;

            if (to.Valid.Count > options.MaxRecipientsPerSend)
                return Results.ValidationProblem(ProfileEndpoints.Problem("to",
                    $"That is {to.Valid.Count} recipients in TO. Each one is sent a separate email, " +
                    $"so a batch is limited to {options.MaxRecipientsPerSend} to keep the request from " +
                    "timing out. Split it across a few sends."));

            if (sentToday + recipientCount > options.DailyRecipientCap)
                return Results.ValidationProblem(ProfileEndpoints.Problem("to",
                    $"That would put {account.EmailAddress} at {sentToday + recipientCount} recipients in 24 hours, " +
                    $"over the {options.DailyRecipientCap} cap. Gmail locks accounts that go too far past this, " +
                    "so the send was stopped. Try again later or use another sender address."));

            // The client shows the duplicate warning, but the server must not take its
            // word for it: re-check here and refuse until the caller confirms.
            if (!request.ConfirmedDuplicates)
            {
                var since = DateTime.UtcNow.AddDays(-options.DuplicateLookbackDays);
                var everyone = to.Valid.Concat(ccList).Concat(bccList).ToList();

                var recent = await db.SentEmails
                    .Where(s => s.UserId == me.User.Id && s.SentUtc >= since && s.Status == SendStatus.Sent)
                    .OrderByDescending(s => s.SentUtc)
                    .Select(s => new { s.ToAddresses, s.CcAddresses, s.BccAddresses })
                    .Take(1000)
                    .ToListAsync(ct);

                var repeats = everyone.Where(address => recent.Any(r =>
                    AddressList.ContainsAddress(r.ToAddresses, address) ||
                    AddressList.ContainsAddress(r.CcAddresses, address) ||
                    AddressList.ContainsAddress(r.BccAddresses, address))).ToList();

                if (repeats.Count > 0)
                    return Results.ValidationProblem(ProfileEndpoints.Problem("to",
                        $"You already emailed {string.Join(", ", repeats)} in the last " +
                        $"{options.DuplicateLookbackDays} days. Confirm to send anyway."));
            }

            var subject = request.Subject.Trim();
            var wasEdited = template is not null &&
                            (!string.Equals(template.Subject.Trim(), subject, StringComparison.Ordinal) ||
                             !string.Equals(sanitizer.Clean(template.BodyHtml), body, StringComparison.Ordinal));

            EmailAttachment? attachment = null;
            if (request.AttachResume && profile.Resume is not null)
            {
                attachment = new EmailAttachment(
                    profile.Resume.FileName, profile.Resume.ContentType, profile.Resume.Content);
            }

            // One message per TO recipient. A single message addressed to a crowd of
            // strangers is structurally a mailshot - filters read it that way, and so does
            // every recipient, who can see they are one of many.
            var messages = new List<OutgoingEmail>(to.Valid.Count);

            for (var index = 0; index < to.Valid.Count; index++)
            {
                // Copies ride on the first message only. Attaching them to all of them would
                // mean whoever you copied receives one per recipient.
                var carriesCopies = index == 0;

                messages.Add(new OutgoingEmail(
                    account.EmailAddress,
                    account.DisplayName,
                    [to.Valid[index]],
                    carriesCopies ? ccList : [],
                    carriesCopies ? bccList : [],
                    subject,
                    body,
                    attachment));
            }

            IReadOnlyList<SendOutcome> outcomes;

            try
            {
                var credentials = new SmtpCredentials(
                    account.SmtpHost, account.SmtpPort, account.UseStartTls,
                    account.SmtpUsername, protector.Unprotect(account.PasswordCipher));

                outcomes = await sender.SendManyAsync(
                    credentials,
                    messages,
                    TimeSpan.FromMilliseconds(options.MinSendDelayMs),
                    TimeSpan.FromMilliseconds(options.MaxSendDelayMs),
                    ct);
            }
            catch (Exception ex)
            {
                // Only reached if the connection itself never came up - a bad password, or
                // an unreachable host. Nothing was sent.
                logger.LogError(ex, "Could not open an SMTP session for {Account}", account.EmailAddress);

                var reason = Truncate(EmailAccountEndpoints.Friendly(ex), 1000);

                db.SentEmails.Add(NewLog(to.Valid.Count > 0 ? to.Valid[0] : "(none)", SendStatus.Failed, reason));
                await db.SaveChangesAsync(ct);

                return Results.Problem(
                    title: "The email could not be sent.",
                    detail: reason,
                    statusCode: StatusCodes.Status502BadGateway);
            }

            // One row per message, so History and duplicate detection stay exact.
            foreach (var outcome in outcomes)
            {
                db.SentEmails.Add(NewLog(
                    outcome.Email.To[0],
                    outcome.Succeeded ? SendStatus.Sent : SendStatus.Failed,
                    outcome.Succeeded ? null : Truncate(outcome.Error ?? "Unknown error", 1000),
                    outcome.Email.Cc,
                    outcome.Email.Bcc));
            }

            if (outcomes.Any(o => o.Succeeded)) account.LastVerifiedUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);

            var failures = outcomes
                .Where(o => !o.Succeeded)
                .Select(o => new SendFailure(o.Email.To[0], o.Error ?? "Unknown error"))
                .ToList();

            return Results.Ok(new SendResponse(
                outcomes.Count(o => o.Succeeded),
                failures.Count,
                attachment is not null,
                failures));

            SentEmail NewLog(
                string recipient,
                SendStatus status,
                string? error,
                IReadOnlyList<string>? cc = null,
                IReadOnlyList<string>? bcc = null) => new()
            {
                UserId = me.User.Id,
                EmailAccountId = account.Id,
                ProfileId = profile.Id,
                TemplateId = template?.Id,
                FromAddress = account.EmailAddress,
                ProfileName = profile.Name,
                TemplateName = template?.Name ?? "(no template)",
                ToAddresses = recipient,
                CcAddresses = cc is { Count: > 0 } ? AddressList.Join(cc) : null,
                BccAddresses = bcc is { Count: > 0 } ? AddressList.Join(bcc) : null,
                RecipientCount = 1 + (cc?.Count ?? 0) + (bcc?.Count ?? 0),
                Subject = subject,
                WasEdited = wasEdited,
                HadResume = attachment is not null,
                Status = status,
                ErrorMessage = error
            };
        });
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
