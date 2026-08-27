using Microsoft.EntityFrameworkCore;
using PitchDesk.Api.Contracts;
using PitchDesk.Api.Data;
using PitchDesk.Api.Domain;
using PitchDesk.Api.Services;

namespace PitchDesk.Api.Endpoints;

public static class PublicEndpoints
{
    public const string RateLimitPolicy = "access-requests";

    public static void MapPublicEndpoints(this IEndpointRouteBuilder app)
    {
        // The only unauthenticated write in the app, so it gets a honeypot and a rate limit.
        app.MapPost("/api/public/access-requests", async (
            AccessRequestSubmission submission, AppDbContext db, IAdminNotifier notifier,
            ILoggerFactory loggerFactory, CancellationToken ct) =>
        {
            var logger = loggerFactory.CreateLogger("PitchDesk.AccessRequests");

            // Bots fill in every field they find. Humans never see this one.
            if (!string.IsNullOrWhiteSpace(submission.Website))
            {
                logger.LogInformation("Discarded a honeypot submission.");
                return Results.Accepted();
            }

            var parsed = AddressList.Parse(submission.Email);
            if (parsed.Valid.Count != 1)
                return Results.ValidationProblem(ProfileEndpoints.Problem("email", "Enter a valid email address."));

            var email = parsed.Valid[0];
            var note = string.IsNullOrWhiteSpace(submission.Note)
                ? null
                : submission.Note.Trim()[..Math.Min(submission.Note.Trim().Length, 1000)];

            // Already asked, or already a user - say the same thing either way so the
            // form cannot be used to discover who has an account.
            var alreadyPending = await db.AccessRequests.AnyAsync(
                r => r.Email == email && r.Status == AccessRequestStatus.Pending, ct);
            var alreadyUser = await db.Users.AnyAsync(u => u.Email == email, ct);

            if (!alreadyPending && !alreadyUser)
            {
                db.AccessRequests.Add(new AccessRequest { Email = email, Note = note });
                await db.SaveChangesAsync(ct);
                await notifier.NotifyAccessRequestAsync(email, note, ct);
            }

            return Results.Accepted();
        })
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicy);
    }
}
