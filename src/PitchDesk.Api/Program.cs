using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PitchDesk.Api.Data;
using PitchDesk.Api.Endpoints;
using PitchDesk.Api.Options;
using PitchDesk.Api.Security;
using PitchDesk.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------- configuration
builder.Services.Configure<EntraOptions>(builder.Configuration.GetSection(EntraOptions.Section));
builder.Services.Configure<AdminOptions>(builder.Configuration.GetSection(AdminOptions.Section));
builder.Services.Configure<AdminMailOptions>(builder.Configuration.GetSection(AdminMailOptions.Section));
builder.Services.Configure<SecurityOptions>(builder.Configuration.GetSection(SecurityOptions.Section));
builder.Services.Configure<SendOptions>(builder.Configuration.GetSection(SendOptions.Section));

var entra = builder.Configuration.GetSection(EntraOptions.Section).Get<EntraOptions>() ?? new EntraOptions();

// ---------------------------------------------------------------- database
// Retry generously: the free-tier database auto-pauses, and the first query after a
// pause has to wait for it to resume. Failing that request would look like an outage.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("Sql"),
        sql =>
        {
            sql.EnableRetryOnFailure(maxRetryCount: 10, maxRetryDelay: TimeSpan.FromSeconds(20), errorNumbersToAdd: null);
            sql.CommandTimeout(90);
        }));

// ---------------------------------------------------------------- authentication
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = entra.Authority;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            // Entra issues the audience as the bare client id or as api://{clientId},
            // depending on how the scope was requested. Accept both.
            ValidAudiences = [entra.Audience, $"api://{entra.Audience}"],
            NameClaimType = "name",
            ClockSkew = TimeSpan.FromMinutes(2)
        };
    });

builder.Services.AddAuthorization();

// ---------------------------------------------------------------- app services
builder.Services.AddScoped<ICurrentUserAccessor, CurrentUserAccessor>();
builder.Services.AddSingleton<ICredentialProtector, AesGcmCredentialProtector>();
builder.Services.AddSingleton<IBodySanitizer, BodySanitizer>();
builder.Services.AddSingleton<IPlainTextConverter, PlainTextConverter>();
builder.Services.AddSingleton<IEmailSender, MailKitEmailSender>();
builder.Services.AddScoped<IAdminNotifier, AdminNotifier>();

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy(PublicEndpoints.RateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0
            }));
});

// Behind the Container Apps ingress, Connection.RemoteIpAddress is the proxy's
// address and is identical for every visitor. Without this the public rate limiter
// partitions on a constant key and throttles everyone as one bucket.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // The ingress is not on a loopback address, so the default known-proxy list
    // would discard its headers.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

const string DevCors = "dev-spa";
builder.Services.AddCors(options =>
    options.AddPolicy(DevCors, policy => policy
        .WithOrigins("http://localhost:5173", "https://localhost:5173")
        .AllowAnyHeader()
        .AllowAnyMethod()));

var app = builder.Build();

// ---------------------------------------------------------------- pipeline
// Must run first so everything downstream sees the caller's real IP.
app.UseForwardedHeaders();

app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var feature = context.Features.Get<IExceptionHandlerFeature>();

    if (feature?.Error is UnauthorizedAccessException unauthorized)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new { title = "Access denied", detail = unauthorized.Message });
        return;
    }

    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new
    {
        title = "Something went wrong.",
        detail = app.Environment.IsDevelopment() ? feature?.Error.ToString() : null
    });
}));

if (app.Environment.IsDevelopment())
{
    app.UseCors(DevCors);
    app.MapOpenApi();
}

app.UseRateLimiter();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

// Deliberately shallow: the container probe must not wake a paused database.
app.MapGet("/healthz", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

// Lets the SPA discover its own Entra settings instead of baking them into the bundle
// at build time, so the same image works in any environment.
app.MapGet("/api/config", (IOptions<EntraOptions> options) => Results.Ok(new
{
    authority = options.Value.Authority,
    audience = options.Value.Audience,
    spaClientId = options.Value.SpaClientId,
    scope = $"api://{options.Value.Audience}/access_as_user"
})).AllowAnonymous();

app.MapMeEndpoints();
app.MapProfileEndpoints();
app.MapTemplateEndpoints();
app.MapEmailAccountEndpoints();
app.MapSendEndpoints();
app.MapHistoryEndpoints();
app.MapPositionEndpoints();
app.MapBlockedDomainEndpoints();
app.MapPublicEndpoints();
app.MapAdminEndpoints();

// Anything that is not an API route is a client-side route.
app.MapFallbackToFile("index.html");

app.Run();
