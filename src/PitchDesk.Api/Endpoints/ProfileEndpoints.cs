using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PitchDesk.Api.Contracts;
using PitchDesk.Api.Data;
using PitchDesk.Api.Domain;
using PitchDesk.Api.Options;
using PitchDesk.Api.Security;

namespace PitchDesk.Api.Endpoints;

public static class ProfileEndpoints
{
    private static readonly string[] AllowedResumeTypes =
    [
        "application/pdf",
        "application/msword",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
    ];

    public static void MapProfileEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/profiles").RequireAuthorization().DisableAntiforgery();

        group.MapGet("", async (ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var profiles = await db.Profiles
                .Where(p => p.UserId == me.User.Id)
                .OrderByDescending(p => p.IsDefault).ThenBy(p => p.Name)
                .Select(p => new ProfileResponse(
                    p.Id,
                    p.Name,
                    p.IsDefault,
                    p.Templates.Count,
                    p.Resume != null,
                    p.Resume!.FileName,
                    (int?)p.Resume!.SizeBytes,
                    (DateTime?)p.Resume!.UpdatedUtc,
                    p.CreatedUtc))
                .ToListAsync(ct);

            return Results.Ok(profiles);
        });

        group.MapPost("", async (
            ProfileRequest request, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);
            var name = (request.Name ?? string.Empty).Trim();

            if (name.Length is 0 or > 120)
                return Results.ValidationProblem(Problem("name", "Give the profile a name of 1-120 characters."));

            if (await db.Profiles.AnyAsync(p => p.UserId == me.User.Id && p.Name == name, ct))
                return Results.ValidationProblem(Problem("name", $"You already have a profile called \"{name}\"."));

            var profile = new Profile { UserId = me.User.Id, Name = name };

            // The first profile is the default, so a single-profile user never has to think
            // about the concept at all.
            profile.IsDefault = !await db.Profiles.AnyAsync(p => p.UserId == me.User.Id, ct);

            db.Profiles.Add(profile);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/profiles/{profile.Id}",
                new ProfileResponse(profile.Id, profile.Name, profile.IsDefault, 0, false, null, null, null, profile.CreatedUtc));
        });

        group.MapPut("/{id:guid}", async (
            Guid id, ProfileRequest request, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);
            var profile = await db.Profiles.FirstOrDefaultAsync(p => p.Id == id && p.UserId == me.User.Id, ct);
            if (profile is null) return Results.NotFound();

            var name = (request.Name ?? string.Empty).Trim();
            if (name.Length is 0 or > 120)
                return Results.ValidationProblem(Problem("name", "Give the profile a name of 1-120 characters."));

            if (await db.Profiles.AnyAsync(p => p.UserId == me.User.Id && p.Name == name && p.Id != id, ct))
                return Results.ValidationProblem(Problem("name", $"You already have a profile called \"{name}\"."));

            profile.Name = name;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        group.MapPost("/{id:guid}/default", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var profile = await db.Profiles.FirstOrDefaultAsync(p => p.Id == id && p.UserId == me.User.Id, ct);
            if (profile is null) return Results.NotFound();

            await ClearDefaultsAsync(db, me.User.Id, id, ct);
            profile.IsDefault = true;
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        });

        group.MapDelete("/{id:guid}", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);
            var profile = await db.Profiles.FirstOrDefaultAsync(p => p.Id == id && p.UserId == me.User.Id, ct);
            if (profile is null) return Results.NotFound();

            var wasDefault = profile.IsDefault;

            // The FK is NO ACTION at the database level (see AppDbContext for why), so the
            // positions have to be detached here or the delete fails.
            var linkedPositions = await db.Positions
                .Where(p => p.ProfileId == profile.Id)
                .ToListAsync(ct);

            foreach (var linked in linkedPositions) linked.ProfileId = null;

            db.Profiles.Remove(profile);
            await db.SaveChangesAsync(ct);

            // Never leave a user with profiles but no default.
            if (wasDefault)
            {
                var replacement = await db.Profiles
                    .Where(p => p.UserId == me.User.Id)
                    .OrderBy(p => p.Name)
                    .FirstOrDefaultAsync(ct);

                if (replacement is not null)
                {
                    replacement.IsDefault = true;
                    await db.SaveChangesAsync(ct);
                }
            }

            return Results.NoContent();
        });

        // ---------- resume ----------

        group.MapPost("/{id:guid}/resume", async (
            Guid id, IFormFile file, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, IOptions<SendOptions> sendOptions, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);
            var profile = await db.Profiles
                .Include(p => p.Resume)
                .FirstOrDefaultAsync(p => p.Id == id && p.UserId == me.User.Id, ct);
            if (profile is null) return Results.NotFound();

            var maxBytes = sendOptions.Value.MaxResumeBytes;

            if (file is null || file.Length == 0)
                return Results.ValidationProblem(Problem("file", "Choose a file to upload."));

            if (file.Length > maxBytes)
                return Results.ValidationProblem(Problem("file",
                    $"That file is {file.Length / 1024 / 1024} MB. The limit is {maxBytes / 1024 / 1024} MB."));

            if (!AllowedResumeTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
                return Results.ValidationProblem(Problem("file", "Upload a PDF, DOC or DOCX file."));

            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, ct);
            var bytes = buffer.ToArray();

            if (profile.Resume is null)
            {
                profile.Resume = new ProfileResume { ProfileId = profile.Id };
                db.ProfileResumes.Add(profile.Resume);
            }

            profile.Resume.FileName = Path.GetFileName(file.FileName);
            profile.Resume.ContentType = file.ContentType;
            profile.Resume.Content = bytes;
            profile.Resume.SizeBytes = bytes.Length;
            profile.Resume.UpdatedUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);

            return Results.Ok(new
            {
                fileName = profile.Resume.FileName,
                sizeBytes = profile.Resume.SizeBytes,
                updatedUtc = profile.Resume.UpdatedUtc
            });
        });

        group.MapGet("/{id:guid}/resume", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var resume = await db.ProfileResumes
                .Where(r => r.ProfileId == id && r.Profile!.UserId == me.User.Id)
                .FirstOrDefaultAsync(ct);

            return resume is null
                ? Results.NotFound()
                : Results.File(resume.Content, resume.ContentType, resume.FileName);
        });

        group.MapDelete("/{id:guid}/resume", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var resume = await db.ProfileResumes
                .Where(r => r.ProfileId == id && r.Profile!.UserId == me.User.Id)
                .FirstOrDefaultAsync(ct);
            if (resume is null) return Results.NotFound();

            db.ProfileResumes.Remove(resume);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    private static async Task ClearDefaultsAsync(AppDbContext db, Guid userId, Guid? except, CancellationToken ct)
    {
        var others = await db.Profiles
            .Where(p => p.UserId == userId && p.IsDefault && (except == null || p.Id != except))
            .ToListAsync(ct);

        foreach (var other in others) other.IsDefault = false;
    }

    internal static Dictionary<string, string[]> Problem(string field, string message) =>
        new() { [field] = [message] };
}
