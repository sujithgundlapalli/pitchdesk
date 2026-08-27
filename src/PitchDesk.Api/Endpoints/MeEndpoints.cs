using PitchDesk.Api.Contracts;
using PitchDesk.Api.Security;

namespace PitchDesk.Api.Endpoints;

public static class MeEndpoints
{
    public static void MapMeEndpoints(this IEndpointRouteBuilder app)
    {
        // The first call the SPA makes after sign-in. It is also what creates the
        // local user row, so everything downstream can assume it exists.
        app.MapGet("/api/me", async (
            ICurrentUserAccessor accessor, HttpContext http, CancellationToken ct) =>
        {
            var me = await accessor.GetAsync(http.User, ct);
            return Results.Ok(new MeResponse(me.User.Id, me.User.Email, me.User.DisplayName, me.IsAdmin));
        }).RequireAuthorization();
    }
}
