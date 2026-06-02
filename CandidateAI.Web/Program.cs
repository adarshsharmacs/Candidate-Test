using CandidateAI.Web.Components;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddControllers();
builder.Services.AddHttpClient<CandidateAI.Web.Services.PDLService>();

// Register your AI Brain so the UI can use it

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddScoped<CandidateAI.Web.Services.AIService>();

// Use a database path that works in both local and Azure environments
var dbPath = Path.Combine(Path.GetTempPath(), "candidateai_candidates.db");
builder.Services.AddDbContextFactory<CandidateAI.Web.Data.CandidateContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));

builder.Services.AddScoped<CandidateAI.Web.Services.StorageService>();
builder.Services.AddScoped<CandidateAI.Web.Services.OutlookService>();
builder.Services.AddScoped<CandidateAI.Web.Services.OutlookComService>();

builder.Services.AddServerSideBlazor()
    .AddCircuitOptions(options => 
    {
        options.DetailedErrors = true;
    })
    .AddHubOptions(options =>
    {
        options.MaximumReceiveMessageSize = 10 * 1024 * 1024; // 10MB
    });

var app = builder.Build();

// Ensure database is created on startup
try
{
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<CandidateAI.Web.Data.CandidateContext>();
        db.Database.EnsureCreated();
    }
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "Database initialization failed");
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();


app.UseAntiforgery();

app.MapStaticAssets();
app.MapControllers();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

using (var scope = app.Services.CreateScope())
{
    var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<CandidateAI.Web.Data.CandidateContext>>();
    using var context = contextFactory.CreateDbContext();
    context.Database.EnsureCreated();
}

app.Run();
