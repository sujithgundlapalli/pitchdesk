using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PitchDesk.Api.Contracts;
using PitchDesk.Api.Data;
using PitchDesk.Api.Domain;
using PitchDesk.Api.Options;
using PitchDesk.Api.Security;
using PitchDesk.Api.Services;

namespace PitchDesk.Api.Endpoints;

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin").RequireAuthorization();

        group.MapGet("/access-requests", async (
            string? status, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, CancellationToken ct) =>
        {
            if (await Deny(accessor, http, ct) is { } denied) return denied;

            var query = db.AccessRequests.AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) &&
                Enum.TryParse<AccessRequestStatus>(status, ignoreCase: true, out var parsed))
            {
                query = query.Where(r => r.Status == parsed);
            }

            var rows = await query
                .OrderBy(r => r.Status)
                .ThenByDescending(r => r.RequestedUtc)
                .Take(500)
                .ToListAsync(ct);

            var items = rows.Select(r => new AccessRequestResponse(
                r.Id, r.Email, r.Note, r.Status.ToString(),
                r.RequestedUtc, r.HandledUtc, r.HandledBy)).ToList();

            return Results.Ok(items);
        });

        // Approving an address is what actually grants access, so the admin needs to be
        // able to do it for someone who never used the public form.
        group.MapPost("/access-requests", async (
            AccessRequestSubmission submission, ICurrentUserAccessor accessor,
            HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            if (await Deny(accessor, http, ct) is { } denied) return denied;
            var me = await accessor.GetAsync(http.User, ct);

            var parsed = AddressList.Parse(submission.Email);
            if (parsed.Valid.Count != 1)
                return Results.ValidationProblem(
                    ProfileEndpoints.Problem("email", "Enter one valid email address."));

            var email = parsed.Valid[0];
            var note = string.IsNullOrWhiteSpace(submission.Note) ? "Added by admin" : submission.Note.Trim();

            var existing = await db.AccessRequests.FirstOrDefaultAsync(r => r.Email == email, ct);

            if (existing is null)
            {
                db.AccessRequests.Add(new AccessRequest
                {
                    Email = email,
                    Note = note,
                    Status = AccessRequestStatus.Approved,
                    HandledUtc = DateTimeOffset.UtcNow,
                    HandledBy = me.User.Email
                });
            }
            else
            {
                existing.Status = AccessRequestStatus.Approved;
                existing.HandledUtc = DateTimeOffset.UtcNow;
                existing.HandledBy = me.User.Email;
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        group.MapPost("/access-requests/{id:guid}", async (
            Guid id, AccessRequestDecision decision, ICurrentUserAccessor accessor,
            HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            if (await Deny(accessor, http, ct) is { } denied) return denied;
            var me = await accessor.GetAsync(http.User, ct);

            if (!Enum.TryParse<AccessRequestStatus>(decision.Status, ignoreCase: true, out var status))
                return Results.ValidationProblem(
                    ProfileEndpoints.Problem("status", "Status must be Pending, Approved or Rejected."));

            var request = await db.AccessRequests.FirstOrDefaultAsync(r => r.Id == id, ct);
            if (request is null) return Results.NotFound();

            request.Status = status;
            request.HandledUtc = status == AccessRequestStatus.Pending ? null : DateTimeOffset.UtcNow;
            request.HandledBy = status == AccessRequestStatus.Pending ? null : me.User.Email;

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        group.MapGet("/users", async (
            ICurrentUserAccessor accessor, HttpContext http, AppDbContext db,
            IOptions<AdminOptions> adminOptions, CancellationToken ct) =>
        {
            if (await Deny(accessor, http, ct) is { } denied) return denied;

            var rows = await db.Users
                .OrderBy(u => u.Email)
                .Select(u => new
                {
                    u.Id, u.Email, u.DisplayName, u.IsActive, u.CreatedUtc, u.LastLoginUtc,
                    ProfileCount = u.Profiles.Count,
                    SentCount = db.SentEmails.Count(s => s.UserId == u.Id)
                })
                .ToListAsync(ct);

            var admins = adminOptions.Value;

            return Results.Ok(rows.Select(u => new AdminUserResponse(
                u.Id, u.Email, u.DisplayName, u.IsActive, admins.IsAdmin(u.Email),
                u.ProfileCount, u.SentCount, u.CreatedUtc, u.LastLoginUtc)));
        });

        group.MapPost("/users/{id:guid}", async (
            Guid id, AdminUserUpdate update, ICurrentUserAccessor accessor,
            HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            if (await Deny(accessor, http, ct) is { } denied) return denied;
            var me = await accessor.GetAsync(http.User, ct);

            if (id == me.User.Id)
                return Results.ValidationProblem(
                    ProfileEndpoints.Problem("isActive", "You cannot disable your own account."));

            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
            if (user is null) return Results.NotFound();

            user.IsActive = update.IsActive;
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        });
    }

    /// <summary>
    /// Disabling in PitchDesk stops the app; it does not revoke the Entra account.
    /// Both steps are in the runbook.
    /// </summary>
    private static async Task<IResult?> Deny(
        ICurrentUserAccessor accessor, HttpContext http, CancellationToken ct)
    {
        var me = await accessor.GetAsync(http.User, ct);
        return me.IsAdmin ? null : Results.Forbid();
    }
}
