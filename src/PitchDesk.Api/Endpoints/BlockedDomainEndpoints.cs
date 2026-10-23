using Microsoft.EntityFrameworkCore;
using PitchDesk.Api.Contracts;
using PitchDesk.Api.Data;
using PitchDesk.Api.Domain;
using PitchDesk.Api.Security;
using PitchDesk.Api.Services;

namespace PitchDesk.Api.Endpoints;

public static class BlockedDomainEndpoints
{
    public static void MapBlockedDomainEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/blocked-domains").RequireAuthorization();

        group.MapGet("", async (ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var rows = await db.BlockedDomains
                .Where(d => d.UserId == me.User.Id)
                .OrderBy(d => d.Domain)
                .Select(d => new BlockedDomainResponse(d.Id, d.Domain, d.Note, d.CreatedUtc))
                .ToListAsync(ct);

            return Results.Ok(rows);
        });

        // Takes a pasted list rather than one domain at a time. Blocking tends to happen in
        // a batch - you give up on a staffing agency and its five sending domains at once.
        group.MapPost("", async (
            BlockedDomainRequest request, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            if (note is { Length: > 300 }) note = note[..300];

            var rejected = new List<string>();
            var wanted = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (var piece in (request.Domains ?? string.Empty)
                     .Split([',', ';', '\n', '\r', '\t', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var normalized = DomainBlocklist.Normalize(piece);

                if (normalized is null) rejected.Add(piece.Trim());
                else if (seen.Add(normalized)) wanted.Add(normalized);
            }

            if (wanted.Count == 0 && rejected.Count == 0)
                return Results.ValidationProblem(ProfileEndpoints.Problem("domains", "Enter at least one domain."));

            var existing = await db.BlockedDomains
                .Where(d => d.UserId == me.User.Id && wanted.Contains(d.Domain))
                .Select(d => d.Domain)
                .ToListAsync(ct);

            var already = new HashSet<string>(existing, StringComparer.Ordinal);
            var added = new List<BlockedDomain>();

            foreach (var domain in wanted.Where(d => !already.Contains(d)))
            {
                var row = new BlockedDomain { UserId = me.User.Id, Domain = domain, Note = note };
                db.BlockedDomains.Add(row);
                added.Add(row);
            }

            if (added.Count > 0) await db.SaveChangesAsync(ct);

            return Results.Ok(new BlockedDomainAddResult(
                added.Select(d => new BlockedDomainResponse(d.Id, d.Domain, d.Note, d.CreatedUtc)).ToList(),
                existing,
                rejected));
        });

        group.MapDelete("/{id:guid}", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var row = await db.BlockedDomains.FirstOrDefaultAsync(d => d.Id == id && d.UserId == me.User.Id, ct);
            if (row is null) return Results.NotFound();

            db.BlockedDomains.Remove(row);
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        });
    }
}
