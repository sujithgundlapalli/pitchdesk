using Microsoft.EntityFrameworkCore;
using PitchDesk.Api.Contracts;
using PitchDesk.Api.Data;
using PitchDesk.Api.Security;

namespace PitchDesk.Api.Endpoints;

public static class HistoryEndpoints
{
    public static void MapHistoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/history").RequireAuthorization();

        group.MapGet("", async (
            Guid? profileId, string? search, DateTimeOffset? from, DateTimeOffset? to,
            int? pageParam, int? pageSizeParam,
            ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            // Capped as well as floored: an absurd page number would overflow the Skip below.
            var page = pageParam is null or < 1 ? 1 : Math.Min(pageParam.Value, 100_000);
            var pageSize = pageSizeParam is null or < 1 or > 100 ? 25 : pageSizeParam.Value;

            var query = db.SentEmails.Where(s => s.UserId == me.User.Id);

            if (profileId is { } pid) query = query.Where(s => s.ProfileId == pid);

            // Absolute instants, not dates. The client turns the day the user picked in the
            // calendar into the start and end of that day *in their own timezone* before
            // sending it, so "30 Aug" means their 30 Aug rather than UTC's. The upper bound
            // is exclusive for the same reason - it is midnight at the start of the next day.
            if (from is { } fromUtc) query = query.Where(s => s.SentUtc >= fromUtc);
            if (to is { } toUtc) query = query.Where(s => s.SentUtc < toUtc);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(s =>
                    s.ToAddresses.Contains(term) ||
                    (s.CcAddresses != null && s.CcAddresses.Contains(term)) ||
                    (s.BccAddresses != null && s.BccAddresses.Contains(term)) ||
                    s.Subject.Contains(term));
            }

            var total = await query.CountAsync(ct);

            var rows = await query
                .OrderByDescending(s => s.SentUtc)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            var items = rows.Select(s => new HistoryItem(
                s.Id, s.SentUtc, s.FromAddress, s.ProfileName, s.TemplateName,
                s.ToAddresses, s.CcAddresses, s.BccAddresses, s.RecipientCount,
                s.Subject, s.WasEdited, s.HadResume, s.Status.ToString(), s.ErrorMessage)).ToList();

            return Results.Ok(new HistoryPage(items, total, page, pageSize));
        });
    }
}
