using AiSecurityGate.Api.Endpoints;
using AiSecurityGate.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// --- Configuration ---
// OpenAI settings are read from appsettings.json / user-secrets / env vars.
// Never commit a real API key. Set it locally with:
//   dotnet user-secrets set "OpenAi:ApiKey" "sk-..."
builder.Services.Configure<OpenAiOptions>(builder.Configuration.GetSection("OpenAi"));

// --- Core services ---
builder.Services.AddSingleton<ISecurityRuleProvider, SecurityRuleProvider>();
builder.Services.AddSingleton<IStaticChecker, StaticRuleChecker>();
builder.Services.AddScoped<VerdictAggregator>();

builder.Services.AddHttpClient<ILlmReviewer, OpenAiReviewer>(client =>
{
    client.BaseAddress = new Uri("https://api.groq.com/openai/v1/");
    client.Timeout = TimeSpan.FromSeconds(60);
});

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapReviewEndpoint();

app.Run();

// Exposed for WebApplicationFactory-based integration tests.
public partial class Program { }
