using SpotifyTracker.Components;
using SpotifyTracker.Data;
using SpotifyTracker.Queries;
using SpotifyTracker.Services;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Listening")
    ?? throw new InvalidOperationException(
        "Connection string 'ConnectionStrings:Listening' not found. Set it with: " +
        "dotnet user-secrets set \"ConnectionStrings:Listening\" " +
        "\"Host=...;Port=5432;Database=spotify_history;Username=spotifystats;Password=...\"");

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Read-only data access; the app connects as the spotifystats role.
builder.Services.AddNpgsqlDataSource(connectionString);
builder.Services.AddSingleton<Db>();
builder.Services.AddSingleton<UserQueries>();
builder.Services.AddSingleton<PlayQueries>();
builder.Services.AddScoped<UserContext>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
