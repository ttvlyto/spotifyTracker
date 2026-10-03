using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Npgsql;
using SpotifyTracker.Auth;
using SpotifyTracker.Commands;
using SpotifyTracker.Components;
using SpotifyTracker.Components.Recap;
using SpotifyTracker.Data;
using SpotifyTracker.Queries;
using SpotifyTracker.Services;
using SpotifyTracker.Themes;

if (args is ["hash-pin", ..])
    return HashPinCommand.Run(args);

var builder = WebApplication.CreateBuilder(args);
// Owner-editable color themes. A broken file is ignored (the built-in theme is used) instead of stopping the app.
builder.Configuration.AddJsonFile(source =>
{
    source.Path = "themes.json";
    source.Optional = true;
    source.ReloadOnChange = true;
    source.OnLoadException = context => context.Ignore = true;
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Read-only data access; the app connects as the spotifystats role.
// Created lazily from configuration so test hosts can override the connection string.
builder.Services.AddSingleton(sp => NpgsqlDataSource.Create(ListeningConnectionString(sp.GetRequiredService<IConfiguration>())));
builder.Services.AddSingleton<Db>();
builder.Services.AddSingleton<UserQueries>();
builder.Services.AddSingleton<ThemeCatalog>();
builder.Services.AddSingleton<PlayQueries>();
builder.Services.AddSingleton<StatsQueries>();
builder.Services.AddSingleton<CatalogQueries>();
builder.Services.AddSingleton<HistoryQueries>();
builder.Services.AddSingleton<ItemQueries>();
builder.Services.AddSingleton<RecapQueries>();
builder.Services.AddRecapCards();
builder.Services.AddSingleton<DashboardData>();
builder.Services.AddSingleton<ItemDetailData>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UserContext>();

// Family profiles: pick a profile, enter its PIN, get a cookie with the users.id.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddSingleton<ProfileDirectory>();
builder.Services.AddSingleton<SessionValidator>();
builder.Services.AddAuthentication(ProfileClaims.Scheme)
    .AddCookie(ProfileClaims.Scheme, options =>
    {
        options.Cookie.Name = ".SpotifyTracker.Profile";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.LoginPath = "/profiles";
        options.AccessDeniedPath = "/profiles";
        options.Events.OnValidatePrincipal = context =>
            context.HttpContext.RequestServices.GetRequiredService<SessionValidator>().ValidateAsync(context);
    });
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

var app = builder.Build();

// Fail at startup, not on the first request, when the connection string is missing.
_ = ListeningConnectionString(app.Configuration);

if (args is ["list-users"])
    return await ListUsersCommand.RunAsync(app.Services, Console.Out);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapStaticAssets().AllowAnonymous();
app.MapPost("/logout", async (HttpContext context) =>
    {
        // The antiforgery middleware only records the verdict; a plain handler must enforce it.
        // The body keeps the status-code-pages re-execute from replaying this POST against the not-found page.
        if (context.Features.Get<IAntiforgeryValidationFeature>() is not { IsValid: true })
            return Results.Text("Invalid antiforgery token.", statusCode: StatusCodes.Status400BadRequest);

        await context.SignOutAsync(ProfileClaims.Scheme);
        return Results.LocalRedirect("/profiles");
    })
    .AllowAnonymous()
    .WithMetadata(new RequireAntiforgeryTokenAttribute());
app.MapPost("/theme", async (HttpContext context, ThemeCatalog themes) =>
    {
        // Same explicit antiforgery enforcement as /logout.
        if (context.Features.Get<IAntiforgeryValidationFeature>() is not { IsValid: true })
            return Results.Text("Invalid antiforgery token.", statusCode: StatusCodes.Status400BadRequest);

        var form = await context.Request.ReadFormAsync();
        var id = form["id"].ToString();
        if (!themes.Valid.Any(t => t.Id == id))
            return Results.Text("Unknown theme.", statusCode: StatusCodes.Status400BadRequest);

        context.Response.Cookies.Append(Preferences.ThemeCookie, id, Preferences.CookieOptions());
        return Results.LocalRedirect(LocalUrl.OrDefault(form["returnUrl"].ToString(), "/"));
    })
    .AllowAnonymous()
    .WithMetadata(new RequireAntiforgeryTokenAttribute());

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
return 0;

static string ListeningConnectionString(IConfiguration configuration)
{
    var connectionString = configuration.GetConnectionString("Listening");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException(
            "Connection string 'ConnectionStrings:Listening' not found or empty. Set it with: " +
            "dotnet user-secrets set \"ConnectionStrings:Listening\" " +
            "\"Host=...;Port=5432;Database=spotify_history;Username=spotifystats;Password=...\" " +
            "or the environment variable ConnectionStrings__Listening.");
    return connectionString;
}

public partial class Program;
