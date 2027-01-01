using Identity.Api.Authentication;
using Identity.Api.Commands;
using Identity.Api.Services;
using Identity.Application;
using Identity.Application.Abstractions;
using Identity.Domain.Apps;
using Identity.Infrastructure;
using Identity.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Shared.Api;

// `new-signing-key` prints a new key pair and exits. Before anything else, because it needs no settings, and it makes the
// ones that are needed below.
if (NewSigningKeyCommand.IsRequested(args))
{
    return NewSigningKeyCommand.Run(Console.Out, Console.Error, outputIsVisible: !Console.IsOutputRedirected);
}

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Listen on the port Render provides; unset locally and in tests, where the usual settings apply.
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
    // Adds the "Authorize" button, so protected operations can be tried from the explorer.
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the accessToken from POST /api/identity/auth/login.",
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
    });
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Requested reset codes go to the console in Development only. No other environment can deliver them yet, so live codes never
// land in hosted logs.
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

// The client's real address and scheme behind Render's proxy.
builder.Services.AddRenderForwardedHeaders();

builder.Services.AddOptions<AuthOptions>()
    .Bind(builder.Configuration.GetSection(AuthOptions.SectionName))
    // One setting for the name that identity writes in a token and the name that every API, this one included, expects.
    .Configure(options => options.Issuer = builder.Configuration[$"{HubTokenOptions.SectionName}:{nameof(HubTokenOptions.Issuer)}"] ?? string.Empty)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<AuthOptions>, AuthOptionsValidator>();
// Handlers take AuthOptions directly, so the Application layer needs no Options package.
builder.Services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<IOptions<AuthOptions>>().Value);

// Browser access from the web app. The policy reads the validated UiCorsOptions, not raw configuration, so a bad
// allow-list stops startup. No credentials: tokens travel in headers, never cookies.
builder.Services.AddUiCorsOptions(builder.Configuration);
builder.Services.AddCors();
builder.Services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>()
    .Configure<IOptions<UiCorsOptions>>((cors, ui) => cors.AddPolicy(UiCorsOptions.PolicyName, policy => policy
        .WithOrigins(ui.Value.AllowedOrigins)
        .WithMethods("GET", "POST", "PUT", "DELETE")
        .WithHeaders("Authorization", "Content-Type")
        .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

// GET /health for Render's health check and the UI's wake-up call. No database check, so it never wakes Neon.
builder.Services.AddHealthChecks();

// Identity checks its own tokens the same way as every other API: as an app, with the code "hub".
builder.Services.AddHubAuthentication(builder.Configuration, App.HubCode);
builder.Services.AddAuthorization(options =>
    options.AddPolicy(AuthPolicies.HubAdminOnly, policy => policy.RequireRole(AppRole.HubAdmin)));

WebApplication app = builder.Build();

// `dotnet run --project identity/Identity.Api -- first-hub-admin` makes the first hub admin and exits. The web server
// never starts in this mode, and nothing creates accounts at normal startup.
if (FirstHubAdminCommandRunner.IsRequested(args))
{
    return await FirstHubAdminCommandRunner.RunAsync(
        app.Services, app.Configuration, Console.Out, Console.Error, CancellationToken.None);
}

// Render sets RENDER_GIT_COMMIT, so the log shows which version is running.
string appCommit = app.Configuration["RENDER_GIT_COMMIT"] ?? "unknown";
app.Logger.LogInformation("Starting ARBC Identity API, commit {Commit}", appCommit);

// Configure the HTTP request pipeline.

// First: everything after it (such as HTTPS redirection) must see the client's real address and scheme, not Render's
// proxy.
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Before UseHttpsRedirection: browsers refuse a redirected preflight (OPTIONS), so CORS must answer it first.
// CorsTests.Preflight_OverHttp_IsAnsweredNotRedirected fails if this moves below.
app.UseCors(UiCorsOptions.PolicyName);

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthWithCommit();

await app.RunAsync();
return 0;

// Exposes the entry point to the test project (WebApplicationFactory<Program> needs a public type).
public partial class Program;
