using Microsoft.EntityFrameworkCore;
using PitchDesk.Api.Contracts;
using PitchDesk.Api.Data;
using PitchDesk.Api.Domain;
using PitchDesk.Api.Security;

namespace PitchDesk.Api.Endpoints;

public static class PositionEndpoints
{
    public static void MapPositionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/positions").RequireAuthorization();

        group.MapGet("", async (
            string? status, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var query = db.Positions.Where(p => p.UserId == me.User.Id);

            if (!string.IsNullOrWhiteSpace(status) &&
                Enum.TryParse<PositionStatus>(status, ignoreCase: true, out var parsed))
            {
                query = query.Where(p => p.Status == parsed);
            }

            // Counts and dates are derived rather than stored. A denormalised counter drifts
            // the moment anything writes outside the happy path, and at this volume the
            // subqueries cost nothing.
            var rows = await query
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.RecruiterEmail,
                    p.Status,
                    p.CreatedUtc,
                    p.ClosedUtc,
                    p.ClosingNote,
                    p.ProfileId,
                    ProfileName = p.Profile != null ? p.Profile.Name : null,
                    EmailCount = db.SentEmails.Count(s => s.PositionId == p.Id && s.Status == SendStatus.Sent),
                    FirstContactedUtc = db.SentEmails
                        .Where(s => s.PositionId == p.Id && s.Status == SendStatus.Sent)
                        .Min(s => (DateTimeOffset?)s.SentUtc),
                    LastContactedUtc = db.SentEmails
                        .Where(s => s.PositionId == p.Id && s.Status == SendStatus.Sent)
                        .Max(s => (DateTimeOffset?)s.SentUtc),
                })
                .ToListAsync(ct);

            // Stalest first, and anything never successfully sent goes to the very top -
            // that is the one actually needing attention.
            var ordered = rows
                .OrderBy(r => r.Status)
                .ThenBy(r => r.LastContactedUtc ?? DateTimeOffset.MinValue)
                .Select(r => new PositionResponse(
                    r.Id, r.Name, r.RecruiterEmail, r.ProfileId, r.ProfileName, r.Status.ToString(),
                    r.EmailCount, r.FirstContactedUtc, r.LastContactedUtc,
                    r.CreatedUtc, r.ClosedUtc, r.ClosingNote))
                .ToList();

            return Results.Ok(ordered);
        });

        group.MapGet("/{id:guid}/emails", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var exists = await db.Positions.AnyAsync(p => p.Id == id && p.UserId == me.User.Id, ct);
            if (!exists) return Results.NotFound();

            var rows = await db.SentEmails
                .Where(s => s.PositionId == id && s.UserId == me.User.Id)
                .OrderByDescending(s => s.SentUtc)
                .ToListAsync(ct);

            return Results.Ok(rows.Select(s => new PositionEmail(
                s.Id, s.SentUtc, s.Subject, s.TemplateName,
                s.Status.ToString(), s.ErrorMessage, s.WasEdited, s.HadResume)));
        });

        group.MapPut("/{id:guid}", async (
            Guid id, RenamePositionRequest request, ICurrentUserAccessor accessor,
            HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var position = await db.Positions.FirstOrDefaultAsync(p => p.Id == id && p.UserId == me.User.Id, ct);
            if (position is null) return Results.NotFound();

            var name = (request.Name ?? string.Empty).Trim();
            if (name.Length is 0 or > 200)
                return Results.ValidationProblem(
                    ProfileEndpoints.Problem("name", "Give the position a name of 1-200 characters."));

            // The recruiter address is deliberately not editable: changing it would orphan
            // every email already recorded against this position.
            position.Name = name;
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        });

        group.MapPost("/{id:guid}/close", async (
            Guid id, ClosePositionRequest request, ICurrentUserAccessor accessor,
            HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var position = await db.Positions.FirstOrDefaultAsync(p => p.Id == id && p.UserId == me.User.Id, ct);
            if (position is null) return Results.NotFound();

            position.Status = PositionStatus.Closed;
            position.ClosedUtc = DateTimeOffset.UtcNow;
            position.ClosingNote = string.IsNullOrWhiteSpace(request.Note)
                ? null
                : request.Note.Trim()[..Math.Min(request.Note.Trim().Length, 500)];

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }
}
