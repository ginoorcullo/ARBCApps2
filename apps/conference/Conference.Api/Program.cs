using Conference.Api.Authentication;
using Conference.Api.Commands;
using Conference.Api.Cors;
using Conference.Api.Hosting;
using Conference.Api.Hubs;
using Conference.Api.Presentations;
using Conference.Api.RateLimiting;
using Conference.Api.Services;
using Conference.Application;
using Conference.Application.Abstractions;
using Conference.Domain.References;
using Conference.Infrastructure;
using Conference.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Listen on the port Render provides (hosting.md); unset locally and in tests, where the usual settings apply.
string? listenUrl = ListenPort.GetUrl(builder.Configuration);
if (listenUrl is not null)
{
    builder.WebHost.UseUrls(listenUrl);
}

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // Adds the "Authorize" button, so protected operations can be tried from the explorer (research R13).
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the accessToken from POST /api/conference/auth/login.",
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
    });
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

// Reset codes go to the console in Development only. Every other environment drops them until email delivery
// exists, so live codes never land in hosted logs (FR-023, research R7).
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<IPasswordResetSender, LoggingPasswordResetSender>();
}
else
{
    builder.Services.AddSingleton<IPasswordResetSender, NullPasswordResetSender>();
}

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

builder.Services.AddOptions<QueueOptions>()
    .Bind(builder.Configuration.GetSection(QueueOptions.SectionName))
    .Validate(options => options.MaxActiveEntries >= 1, "Queue:MaxActiveEntries must be a whole number of at least 1.")
    .ValidateOnStart();
// Handlers take QueueOptions directly, so the Application layer needs no Options package (feature 004, research R10).
builder.Services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<IOptions<QueueOptions>>().Value);

// Presentation limits (feature 016, research R13). Bad values stop startup. The store and the controller take the
// options directly, like QueueOptions.
builder.Services.AddOptions<PresentationOptions>()
    .Bind(builder.Configuration.GetSection(PresentationOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<PresentationOptions>, PresentationOptionsValidator>();
builder.Services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<IOptions<PresentationOptions>>().Value);

// Flood limit on guest question submissions (feature 007, research R4). Bad values stop startup.
builder.Services.AddOptions<QuestionSubmitLimitOptions>()
    .Bind(builder.Configuration.GetSection(QuestionSubmitLimitOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<QuestionSubmitLimitOptions>, QuestionSubmitLimitOptionsValidator>();
builder.Services.AddQuestionSubmitLimiter();

// The guest's real address and scheme behind Render's proxy (research R6, hosting.md).
builder.Services.AddRenderForwardedHeaders();

builder.Services.AddOptions<AuthOptions>()
    .Bind(builder.Configuration.GetSection(AuthOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<AuthOptions>, AuthOptionsValidator>();
// Handlers take AuthOptions directly, so the Application layer needs no Options package (research R10).
builder.Services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<IOptions<AuthOptions>>().Value);

// Browser access from the web app (feature 006, research R10). The policy reads the validated UiCorsOptions, not
// raw configuration, so a bad allow-list stops startup. No credentials: tokens travel in headers, never cookies.
builder.Services.AddOptions<UiCorsOptions>()
    .Bind(builder.Configuration.GetSection(UiCorsOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<UiCorsOptions>, UiCorsOptionsValidator>();
builder.Services.AddCors();
builder.Services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>()
    .Configure<IOptions<UiCorsOptions>>((cors, ui) => cors.AddPolicy(UiCorsOptions.PolicyName, policy => policy
        .WithOrigins(ui.Value.AllowedOrigins)
        // DELETE since feature 016: cancel an upload, remove a presentation, stop presenting (research R11).
        .WithMethods("GET", "POST", "PUT", "DELETE")
        .WithHeaders("Authorization", "Content-Type", QuestionSubmitLimiter.GuestIdHeader)
        .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

// Live updates for the host screens and the display (feature 014): the hub and the notifier the handlers call.
builder.Services.AddLiveUpdates();
// The presentation hub's notifier (feature 016).
builder.Services.AddPresentationLive();

// GET /health for Render's health check and the UI's wake-up call. No database check, so it never wakes Neon (R11).
builder.Services.AddHealthChecks();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.ConfigureOptions<JwtBearerSetup>();
builder.Services.AddAuthorization(options =>
{
    // The role claim holds the AccessId name, so the question policies come straight from the Domain's lists (R2).
    options.AddPolicy(AuthPolicies.AdminOnly, policy => policy.RequireRole(nameof(AccessId.Admin)));
    options.AddPolicy(AuthPolicies.HostOrAdmin, policy => policy.RequireRole(RoleNames(AccessPermissions.QueueManagers)));
    options.AddPolicy(AuthPolicies.CoHostOrAbove, policy => policy.RequireRole(RoleNames(AccessPermissions.PoolSifters)));
    options.AddPolicy(AuthPolicies.SpeakerOrAdmin, policy => policy.RequireRole(RoleNames(AccessPermissions.Presenters)));
});

static string[] RoleNames(IEnumerable<AccessId> levels) => levels.Select(level => level.ToString()).ToArray();

WebApplication app = builder.Build();

// `dotnet run --project apps/conference/Conference.Api -- seed-admin` creates the first Admin and exits (FR-003a).
// The web server never starts in this mode, and nothing creates accounts at normal startup.
if (SeedAdminCommandRunner.IsRequested(args))
{
    return await SeedAdminCommandRunner.RunAsync(app.Services, app.Configuration, CancellationToken.None);
}

// Render sets RENDER_GIT_COMMIT, so the log shows which version is running (feature 010 research R5).
string appCommit = app.Configuration["RENDER_GIT_COMMIT"] ?? "unknown";
app.Logger.LogInformation("Starting Conference Ask Us API, commit {Commit}", appCommit);

// Configure the HTTP request pipeline.

// First: everything after it (HTTPS redirection, the flood limit) must see the client's real address and scheme,
// not Render's proxy (feature 007, research R6).
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Before UseHttpsRedirection: browsers refuse a redirected preflight (OPTIONS), so CORS must answer it first.
// CorsTests.Preflight_OverHttp_IsAnsweredNotRedirected fails if this moves below.
app.UseCors(UiCorsOptions.PolicyName);

// CORS doesn't apply to WebSockets, so the hub checks Origin against the same allow-list itself (feature 014, R5).
app.UseHubOriginCheck();

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

// After UseCors, so a 429 carries CORS headers; otherwise the browser reports it as unreachable (research R7).
app.UseRateLimiter();

app.MapControllers();
// WebSockets only: clients skip negotiation, so the browser sends no HTTP request here and needs no CORS (research R1).
app.MapHub<QuestionsHub>(LiveUpdatesSetup.HubPath, options => options.Transports = HttpTransportType.WebSockets);
app.MapHub<PresentationHub>(PresentationLiveSetup.HubPath, options => options.Transports = HttpTransportType.WebSockets);
// X-App-Commit: a conference-migrate-* release waits until this shows the tagged commit, which proves
// the new version is serving (feature 011 research R4). The body stays "Healthy".
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = (context, report) =>
    {
        context.Response.Headers["X-App-Commit"] = appCommit;
        context.Response.ContentType = "text/plain";
        return context.Response.WriteAsync(report.Status.ToString(), context.RequestAborted);
    },
}).AllowAnonymous();

await app.RunAsync();
return 0;

// Exposes the entry point to the test project (WebApplicationFactory<Program> needs a public type).
public partial class Program;
