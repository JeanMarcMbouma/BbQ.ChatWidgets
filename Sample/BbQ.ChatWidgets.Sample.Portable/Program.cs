using System.Net;
using System.Security.Cryptography;
using System.Text;
using BbQ.ChatWidgets.A2UI;
using BbQ.ChatWidgets.AGUi;
using BbQ.ChatWidgets.Interactions;
using BbQ.ChatWidgets.Mcp;
using BbQ.ChatWidgets.Sample.Portable;

var web = args.Contains("--web", StringComparer.Ordinal);

var path = Environment.GetEnvironmentVariable("CHATWIDGETS_DB") ??
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChatWidgets", "demo.sqlite");
if (!Path.IsPathFullyQualified(path)) throw new InvalidOperationException("CHATWIDGETS_DB must be an absolute path.");
Directory.CreateDirectory(Path.GetDirectoryName(path)!);

void Register(IServiceCollection services, ILoggingBuilder logging)
{
    logging.ClearProviders();
    logging.SetMinimumLevel(LogLevel.Warning);
    logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
    services.AddSingleton<IInteractionRuntime>(_ => ShipmentDemo.Create(path));
    services.AddScoped(_ => new InteractionActor("sample", "demo-user"));
}

var resource = Path.Combine(AppContext.BaseDirectory, "interaction.html");
var html = File.Exists(resource) ? File.ReadAllText(resource) : null;
if (!web)
{
    var local = Host.CreateApplicationBuilder(args);
    Register(local.Services, local.Logging);
    local.Services.AddMcpServer().WithStdioServerTransport()
        .WithChatWidgets(sp => sp.GetRequiredService<InteractionActor>(), html, choice => choice.Action == "refund");
    await local.Build().RunAsync();
    return;
}

var builder = WebApplication.CreateBuilder(args.Where(arg => arg != "--web").ToArray());
Register(builder.Services, builder.Logging);
var mcp = builder.Services.AddMcpServer();

var agentKey = RequireSecret("CHATWIDGETS_AGENT_KEY");
var reviewKey = RequireSecret("CHATWIDGETS_REVIEW_KEY");
if (agentKey == reviewKey) throw new InvalidOperationException("Agent and reviewer must have separate credentials.");
var port = int.Parse(Environment.GetEnvironmentVariable("CHATWIDGETS_PORT") ?? "5184");
builder.WebHost.UseStaticWebAssets();
builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port));
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
mcp.WithHttpTransport(options => options.Stateless = true)
    .WithChatWidgets(sp => sp.GetRequiredService<InteractionActor>(), html);
var app = builder.Build();

// Loopback demonstration only. Use a real identity provider, per-user policies and TLS in a deployed host.
app.Use(async (context, next) =>
{
    var request = context.Request;
    if (request.Host.Host != "127.0.0.1" || request.Host.Port != port ||
        (request.Headers.ContainsKey("Origin") && request.Headers.Origin != $"http://127.0.0.1:{port}"))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["Content-Security-Policy"] = "frame-ancestors 'none'";
    if (request.Path.StartsWithSegments("/mcp") || request.Path.StartsWithSegments("/ag-ui") ||
        request.Path.StartsWithSegments("/a2ui"))
    {
        if (!Matches(request.Headers.Authorization.ToString(), "Bearer " + agentKey))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
    }
    else
    {
        // Use browser HTTP Basic on loopback only. This secret never passes through the agent.
        var expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("reviewer:" + reviewKey));
        if (!Matches(request.Headers.Authorization.ToString(), expected))
        {
            context.Response.Headers.WWWAuthenticate = "Basic realm=\"ChatWidgets demo reviewer\"";
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
    }
    await next();
});
app.UseStaticFiles();
app.UseAntiforgery();
app.MapMcp("/mcp");
app.MapChatWidgetsAgUi("/ag-ui");
app.MapChatWidgetsA2UI("/a2ui");
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await app.RunAsync();

static bool Matches(string value, string expected) =>
    CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(value), Encoding.UTF8.GetBytes(expected));

static string RequireSecret(string name) =>
    Environment.GetEnvironmentVariable(name) is { Length: >= 20 } value
        ? value : throw new InvalidOperationException($"Set {name} to a unique random value of at least 20 characters.");
