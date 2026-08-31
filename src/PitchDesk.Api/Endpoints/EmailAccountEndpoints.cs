using Microsoft.EntityFrameworkCore;
using PitchDesk.Api.Contracts;
using PitchDesk.Api.Data;
using PitchDesk.Api.Domain;
using PitchDesk.Api.Security;
using PitchDesk.Api.Services;

namespace PitchDesk.Api.Endpoints;

public static class EmailAccountEndpoints
{
    public static void MapEmailAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/email-accounts").RequireAuthorization();

        group.MapGet("", async (
            ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var accounts = await db.EmailAccounts
                .Where(a => a.UserId == me.User.Id)
                .OrderByDescending(a => a.IsDefault).ThenBy(a => a.EmailAddress)
                .Select(a => new EmailAccountResponse(
                    a.Id, a.EmailAddress, a.DisplayName, a.SmtpHost, a.SmtpPort,
                    a.UseStartTls, a.SmtpUsername, a.IsDefault, a.LastVerifiedUtc))
                .ToListAsync(ct);

            return Results.Ok(accounts);
        });

        group.MapPost("", async (
            EmailAccountRequest request, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, ICredentialProtector protector, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            if (Validate(request, requirePassword: true) is { } error) return error;

            var address = request.EmailAddress.Trim();
            if (await db.EmailAccounts.AnyAsync(a => a.UserId == me.User.Id && a.EmailAddress == address, ct))
                return Results.ValidationProblem(
                    ProfileEndpoints.Problem("emailAddress", $"{address} is already set up."));

            var account = new EmailAccount
            {
                UserId = me.User.Id,
                EmailAddress = address,
                DisplayName = request.DisplayName.Trim(),
                SmtpHost = string.IsNullOrWhiteSpace(request.SmtpHost) ? "smtp.gmail.com" : request.SmtpHost.Trim(),
                SmtpPort = request.SmtpPort ?? 587,
                UseStartTls = request.UseStartTls ?? true,
                SmtpUsername = string.IsNullOrWhiteSpace(request.SmtpUsername) ? address : request.SmtpUsername.Trim(),
                PasswordCipher = protector.Protect(StripSpaces(request.AppPassword!))
            };

            var isFirst = !await db.EmailAccounts.AnyAsync(a => a.UserId == me.User.Id, ct);
            account.IsDefault = request.IsDefault || isFirst;
            if (account.IsDefault) await ClearDefaultsAsync(db, me.User.Id, null, ct);

            db.EmailAccounts.Add(account);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/email-accounts/{account.Id}", ToResponse(account));
        });

        group.MapPut("/{id:guid}", async (
            Guid id, EmailAccountRequest request, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, ICredentialProtector protector, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var account = await db.EmailAccounts.FirstOrDefaultAsync(a => a.Id == id && a.UserId == me.User.Id, ct);
            if (account is null) return Results.NotFound();

            if (Validate(request, requirePassword: false) is { } error) return error;

            var address = request.EmailAddress.Trim();
            if (await db.EmailAccounts.AnyAsync(a => a.UserId == me.User.Id && a.EmailAddress == address && a.Id != id, ct))
                return Results.ValidationProblem(
                    ProfileEndpoints.Problem("emailAddress", $"{address} is already set up."));

            account.EmailAddress = address;
            account.DisplayName = request.DisplayName.Trim();
            account.SmtpHost = string.IsNullOrWhiteSpace(request.SmtpHost) ? "smtp.gmail.com" : request.SmtpHost.Trim();
            account.SmtpPort = request.SmtpPort ?? 587;
            account.UseStartTls = request.UseStartTls ?? true;
            account.SmtpUsername = string.IsNullOrWhiteSpace(request.SmtpUsername) ? address : request.SmtpUsername.Trim();

            // An empty password means "leave the stored one alone".
            if (!string.IsNullOrWhiteSpace(request.AppPassword))
            {
                account.PasswordCipher = protector.Protect(StripSpaces(request.AppPassword));
                account.LastVerifiedUtc = null;
            }

            if (request.IsDefault && !account.IsDefault)
            {
                await ClearDefaultsAsync(db, me.User.Id, id, ct);
                account.IsDefault = true;
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        group.MapPost("/{id:guid}/default", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var account = await db.EmailAccounts.FirstOrDefaultAsync(a => a.Id == id && a.UserId == me.User.Id, ct);
            if (account is null) return Results.NotFound();

            await ClearDefaultsAsync(db, me.User.Id, id, ct);
            account.IsDefault = true;
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        });

        // Proves the credentials work before the user discovers it mid-send.
        group.MapPost("/{id:guid}/verify", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db,
            ICredentialProtector protector, IEmailSender sender, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var account = await db.EmailAccounts.FirstOrDefaultAsync(a => a.Id == id && a.UserId == me.User.Id, ct);
            if (account is null) return Results.NotFound();

            try
            {
                var credentials = new SmtpCredentials(
                    account.SmtpHost, account.SmtpPort, account.UseStartTls,
                    account.SmtpUsername, protector.Unprotect(account.PasswordCipher));

                await sender.VerifyAsync(credentials, ct);

                account.LastVerifiedUtc = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);

                return Results.Ok(new { ok = true, verifiedUtc = account.LastVerifiedUtc });
            }
            catch (Exception ex)
            {
                return Results.Ok(new { ok = false, error = Friendly(ex) });
            }
        });

        group.MapDelete("/{id:guid}", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var account = await db.EmailAccounts.FirstOrDefaultAsync(a => a.Id == id && a.UserId == me.User.Id, ct);
            if (account is null) return Results.NotFound();

            var wasDefault = account.IsDefault;
            db.EmailAccounts.Remove(account);
            await db.SaveChangesAsync(ct);

            if (wasDefault)
            {
                var replacement = await db.EmailAccounts
                    .Where(a => a.UserId == me.User.Id)
                    .OrderBy(a => a.EmailAddress)
                    .FirstOrDefaultAsync(ct);

                if (replacement is not null)
                {
                    replacement.IsDefault = true;
                    await db.SaveChangesAsync(ct);
                }
            }

            return Results.NoContent();
        });
    }

    internal static string Friendly(Exception ex) => ex switch
    {
        MailKit.Security.AuthenticationException =>
            "The mail server rejected those credentials. For Gmail this almost always means you used your normal " +
            "password instead of a 16-character App Password, or 2-Step Verification is off.",
        MailKit.Net.Smtp.SmtpCommandException smtp =>
            $"The mail server refused the request: {smtp.Message}",
        System.Net.Sockets.SocketException =>
            "Could not reach the mail server. Check the host name and port.",
        TimeoutException => "The mail server did not respond in time.",
        _ => ex.Message
    };

    private static string StripSpaces(string value) => value.Replace(" ", string.Empty).Trim();

    private static EmailAccountResponse ToResponse(EmailAccount a) => new(
        a.Id, a.EmailAddress, a.DisplayName, a.SmtpHost, a.SmtpPort,
        a.UseStartTls, a.SmtpUsername, a.IsDefault, a.LastVerifiedUtc);

    private static IResult? Validate(EmailAccountRequest request, bool requirePassword)
    {
        var parsed = AddressList.Parse(request.EmailAddress);
        if (parsed.Valid.Count != 1)
            return Results.ValidationProblem(ProfileEndpoints.Problem("emailAddress", "Enter one valid email address."));

        if (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Trim().Length > 200)
            return Results.ValidationProblem(ProfileEndpoints.Problem("displayName",
                "Enter the name recipients should see, up to 200 characters."));

        if (request.SmtpPort is { } port && (port < 1 || port > 65535))
            return Results.ValidationProblem(ProfileEndpoints.Problem("smtpPort", "Port must be between 1 and 65535."));

        if (requirePassword && string.IsNullOrWhiteSpace(request.AppPassword))
            return Results.ValidationProblem(ProfileEndpoints.Problem("appPassword", "Paste the App Password."));

        return null;
    }

    private static async Task ClearDefaultsAsync(AppDbContext db, Guid userId, Guid? except, CancellationToken ct)
    {
        var others = await db.EmailAccounts
            .Where(a => a.UserId == userId && a.IsDefault && (except == null || a.Id != except))
            .ToListAsync(ct);

        foreach (var other in others) other.IsDefault = false;
    }
}
