using Microsoft.EntityFrameworkCore;
using PitchDesk.Api.Contracts;
using PitchDesk.Api.Data;
using PitchDesk.Api.Domain;
using PitchDesk.Api.Security;
using PitchDesk.Api.Services;

namespace PitchDesk.Api.Endpoints;

public static class TemplateEndpoints
{
    public static void MapTemplateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/templates").RequireAuthorization();

        group.MapGet("", async (
            Guid? profileId, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var query = db.Templates.Where(t => t.Profile!.UserId == me.User.Id);
            if (profileId is { } pid) query = query.Where(t => t.ProfileId == pid);

            var templates = await query
                .OrderBy(t => t.Profile!.Name).ThenByDescending(t => t.IsDefault).ThenBy(t => t.Name)
                .Select(t => new TemplateResponse(
                    t.Id, t.ProfileId, t.Profile!.Name, t.Name, t.Subject, t.BodyHtml, t.IsDefault, t.UpdatedUtc))
                .ToListAsync(ct);

            return Results.Ok(templates);
        });

        group.MapGet("/{id:guid}", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var template = await db.Templates
                .Where(t => t.Id == id && t.Profile!.UserId == me.User.Id)
                .Select(t => new TemplateResponse(
                    t.Id, t.ProfileId, t.Profile!.Name, t.Name, t.Subject, t.BodyHtml, t.IsDefault, t.UpdatedUtc))
                .FirstOrDefaultAsync(ct);

            return template is null ? Results.NotFound() : Results.Ok(template);
        });

        app.MapPost("/api/profiles/{profileId:guid}/templates", async (
            Guid profileId, TemplateRequest request, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, IBodySanitizer sanitizer, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var profile = await db.Profiles.FirstOrDefaultAsync(
                p => p.Id == profileId && p.UserId == me.User.Id, ct);
            if (profile is null) return Results.NotFound();

            if (Validate(request) is { } error) return error;

            var name = request.Name.Trim();
            if (await db.Templates.AnyAsync(t => t.ProfileId == profileId && t.Name == name, ct))
                return Results.ValidationProblem(
                    ProfileEndpoints.Problem("name", $"\"{name}\" already exists under this profile."));

            var template = new Template
            {
                ProfileId = profileId,
                Name = name,
                Subject = request.Subject.Trim(),
                BodyHtml = sanitizer.Clean(request.BodyHtml)
            };

            var isFirst = !await db.Templates.AnyAsync(t => t.ProfileId == profileId, ct);
            template.IsDefault = request.IsDefault || isFirst;

            if (template.IsDefault) await ClearDefaultsAsync(db, profileId, null, ct);

            db.Templates.Add(template);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/templates/{template.Id}", new TemplateResponse(
                template.Id, profileId, profile.Name, template.Name, template.Subject,
                template.BodyHtml, template.IsDefault, template.UpdatedUtc));
        }).RequireAuthorization();

        group.MapPut("/{id:guid}", async (
            Guid id, TemplateRequest request, ICurrentUserAccessor accessor, HttpContext http,
            AppDbContext db, IBodySanitizer sanitizer, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var template = await db.Templates
                .Include(t => t.Profile)
                .FirstOrDefaultAsync(t => t.Id == id && t.Profile!.UserId == me.User.Id, ct);
            if (template is null) return Results.NotFound();

            if (Validate(request) is { } error) return error;

            var name = request.Name.Trim();
            if (await db.Templates.AnyAsync(t => t.ProfileId == template.ProfileId && t.Name == name && t.Id != id, ct))
                return Results.ValidationProblem(
                    ProfileEndpoints.Problem("name", $"\"{name}\" already exists under this profile."));

            template.Name = name;
            template.Subject = request.Subject.Trim();
            template.BodyHtml = sanitizer.Clean(request.BodyHtml);
            template.UpdatedUtc = DateTimeOffset.UtcNow;

            if (request.IsDefault && !template.IsDefault)
            {
                await ClearDefaultsAsync(db, template.ProfileId, id, ct);
                template.IsDefault = true;
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        group.MapPost("/{id:guid}/default", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var template = await db.Templates
                .FirstOrDefaultAsync(t => t.Id == id && t.Profile!.UserId == me.User.Id, ct);
            if (template is null) return Results.NotFound();

            await ClearDefaultsAsync(db, template.ProfileId, id, ct);
            template.IsDefault = true;
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        });

        group.MapDelete("/{id:guid}", async (
            Guid id, ICurrentUserAccessor accessor, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);

            var template = await db.Templates
                .FirstOrDefaultAsync(t => t.Id == id && t.Profile!.UserId == me.User.Id, ct);
            if (template is null) return Results.NotFound();

            var wasDefault = template.IsDefault;
            var profileId = template.ProfileId;

            db.Templates.Remove(template);
            await db.SaveChangesAsync(ct);

            // Never leave a profile with templates but no default.
            if (wasDefault)
            {
                var replacement = await db.Templates
                    .Where(t => t.ProfileId == profileId)
                    .OrderBy(t => t.Name)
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

    private static IResult? Validate(TemplateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 120)
            return Results.ValidationProblem(ProfileEndpoints.Problem("name", "Give the template a name of 1-120 characters."));

        if (string.IsNullOrWhiteSpace(request.Subject) || request.Subject.Trim().Length > 300)
            return Results.ValidationProblem(ProfileEndpoints.Problem("subject", "Give the template a subject of 1-300 characters."));

        if (string.IsNullOrWhiteSpace(request.BodyHtml))
            return Results.ValidationProblem(ProfileEndpoints.Problem("bodyHtml", "The body cannot be empty."));

        return null;
    }

    private static async Task ClearDefaultsAsync(AppDbContext db, Guid profileId, Guid? except, CancellationToken ct)
    {
        var others = await db.Templates
            .Where(t => t.ProfileId == profileId && t.IsDefault && (except == null || t.Id != except))
            .ToListAsync(ct);

        foreach (var other in others) other.IsDefault = false;
    }
}
