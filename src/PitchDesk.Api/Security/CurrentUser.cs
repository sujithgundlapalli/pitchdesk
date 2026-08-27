using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PitchDesk.Api.Data;
using PitchDesk.Api.Domain;
using PitchDesk.Api.Options;

namespace PitchDesk.Api.Security;

public sealed record CurrentUser(AppUser User, bool IsAdmin);

/// <summary>
/// Resolves the signed-in principal to an AppUser row, creating it on first sign-in.
/// Admin status comes from configuration, never from the database, so it cannot be
/// escalated by editing data.
/// </summary>
public interface ICurrentUserAccessor
{
    Task<CurrentUser> GetAsync(ClaimsPrincipal principal, CancellationToken ct = default);
}

public sealed class CurrentUserAccessor(
    AppDbContext db,
    IOptions<AdminOptions> adminOptions,
    ILogger<CurrentUserAccessor> logger) : ICurrentUserAccessor
{
    private CurrentUser? _cached;

    public async Task<CurrentUser> GetAsync(ClaimsPrincipal principal, CancellationToken ct = default)
    {
        if (_cached is not null) return _cached;

        var objectId = FirstClaim(principal,
            "oid",
            "http://schemas.microsoft.com/identity/claims/objectidentifier");

        if (string.IsNullOrWhiteSpace(objectId))
            throw new UnauthorizedAccessException("Token is missing the object id (oid) claim.");

        var email = FirstClaim(principal,
            "email",
            ClaimTypes.Email,
            "preferred_username",
            "upn");

        // Local accounts in an external tenant can surface the address only in emails[].
        email ??= principal.FindAll("emails").Select(c => c.Value).FirstOrDefault();

        var displayName = FirstClaim(principal, "name", ClaimTypes.Name) ?? email ?? "PitchDesk user";

        var user = await db.Users.FirstOrDefaultAsync(u => u.EntraObjectId == objectId, ct);

        if (user is null)
        {
            user = new AppUser
            {
                EntraObjectId = objectId,
                Email = email ?? $"{objectId}@unknown.local",
                DisplayName = displayName,
                LastLoginUtc = DateTime.UtcNow
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Provisioned local record for {Email}", user.Email);
        }
        else
        {
            var changed = false;

            if (!string.IsNullOrWhiteSpace(email) &&
                !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                user.Email = email;
                changed = true;
            }

            if (!string.Equals(user.DisplayName, displayName, StringComparison.Ordinal))
            {
                user.DisplayName = displayName;
                changed = true;
            }

            // Only touch LastLoginUtc once an hour so a busy session isn't one write per request.
            if (user.LastLoginUtc is null || user.LastLoginUtc < DateTime.UtcNow.AddHours(-1))
            {
                user.LastLoginUtc = DateTime.UtcNow;
                changed = true;
            }

            if (changed) await db.SaveChangesAsync(ct);
        }

        if (!user.IsActive)
            throw new UnauthorizedAccessException("This account has been disabled.");

        _cached = new CurrentUser(user, adminOptions.Value.IsAdmin(user.Email));
        return _cached;
    }

    private static string? FirstClaim(ClaimsPrincipal principal, params string[] types)
    {
        foreach (var type in types)
        {
            var value = principal.FindFirstValue(type);
            if (!string.IsNullOrWhiteSpace(value)) return value;
        }
        return null;
    }
}
