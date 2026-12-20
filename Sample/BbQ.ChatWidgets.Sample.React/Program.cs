using BbQ.ChatWidgets.Sample.Shared.Workflows;
using BbQ.ChatWidgets.Agents.Abstractions;
using BbQ.ChatWidgets.Extensions;
using BbQ.ChatWidgets.Options;
using BbQ.ChatWidgets.Sample.Shared;
using BbQ.ChatWidgets.Sample.Shared.Agents;
using BbQ.ChatWidgets.Sample.Shared.Services;
using Microsoft.Extensions.AI;

/// <summary>
/// BbQ.ChatWidgets Web API Sample Application
/// 
/// This sample demonstrates:
/// - Using OpenAI chat client with BbQ.ChatWidgets
/// - ASP.NET Core Web API with chat endpoints
/// - React frontend consuming the chat API
/// - Widget-based interactive UI
/// - Typed action handlers with IWidgetAction<T>
/// - Triage agent with intent classification and agent routing
/// - Agent-to-agent communication through metadata
/// </summary>
/// 
var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = false;
    options.ValidateOnBuild = true;
});
// Add services to the container
var configuration = builder.Configuration;
var services = builder.Services;

// Configure OpenAI chat client factory
var openaiModelId = configuration["OpenAI:ModelId"] ?? "gpt-4o-mini";
var openaiApiKey = configuration["OpenAI:ApiKey"];

// The public playground works without a provider. Live APIs need explicit production opt-in.
if (string.IsNullOrWhiteSpace(openaiApiKey) ||
    (!builder.Environment.IsDevelopment() && !configuration.GetValue<bool>("Demo:EnableLiveApi")))
{
    var playgroundApp = builder.Build();
    playgroundApp.UseDefaultFiles();
    playgroundApp.UseStaticFiles();
    playgroundApp.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/sample"))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(new { error = "Live examples are disabled. Configure an AI provider and enable the live API in a protected environment." });
            return;
        }
        await next();
    });
    playgroundApp.MapGet("/health", () => Results.Ok(new { status = "healthy", mode = "playground" }));
    playgroundApp.MapFallbackToFile("index.html");
    playgroundApp.Run();
    return;
}

var clientOptions = new OpenAI.OpenAIClientOptions();
if (!string.IsNullOrWhiteSpace(configuration["OpenAI:Endpoint"]))
{
    clientOptions.Endpoint = new Uri(configuration["OpenAI:Endpoint"]!, UriKind.Absolute);
}

IChatClient openaiClient =
    new OpenAI.Chat.ChatClient(openaiModelId, new System.ClientModel.ApiKeyCredential(openaiApiKey), clientOptions)
    .AsIChatClient();

IChatClient chatClient = new ChatClientBuilder(openaiClient)
    .ConfigureOptions(options =>
    {
        options.Temperature = configuration.GetValue<float?>("OpenAI:Temperature") ?? 0;
        options.MaxOutputTokens = configuration.GetValue<int?>("OpenAI:MaxOutputTokens") ?? 1024;
        if (options.ResponseFormat is ChatResponseFormatJson { Schema: { } schema }
            && Uri.TryCreate(configuration["OpenAI:Endpoint"], UriKind.Absolute, out var endpoint) && endpoint.IsLoopback)
        {
            // The OpenAI adapter rewrites constraints such as minItems into prose.
            // Local grammar servers need the original schema to enforce them.
            options.RawRepresentationFactory = _ => new OpenAI.Chat.ChatCompletionOptions
            {
                ResponseFormat = OpenAI.Chat.ChatResponseFormat.CreateJsonSchemaFormat(
                    "widget_response", BinaryData.FromString(schema.GetRawText()), jsonSchemaIsStrict: true)
            };
            options.ResponseFormat = null;
        }
    })
    .UseFunctionInvocation()
    .Build();

// Register BbQ.ChatWidgets services
services.AddDamagedShipmentSample();
services.AddBbQChatWidgets(bbqOptions =>
{
    bbqOptions.EnableWorkflowPreviews = true;
    bbqOptions.RoutePrefix = "/api/chat";
    bbqOptions.WidgetGenerationMode = (configuration.GetValue<bool?>("OpenAI:UseStructuredResponses")
        ?? (Uri.TryCreate(configuration["OpenAI:Endpoint"], UriKind.Absolute, out var endpoint) && endpoint.IsLoopback))
        ? WidgetGenerationMode.StructuredResponse : WidgetGenerationMode.StrictToolCall;
    bbqOptions.RequireWidgetDecision = true;
    bbqOptions.ChatClientFactory = sp => chatClient;
    bbqOptions.EnablePersona = true;
    bbqOptions.WidgetRegistryConfigurator = registry =>
    {
        // Additional custom widget registrations can go here
        registry.Register(new BbQ.ChatWidgets.Models.ButtonWidget("Say hello", "greet"));
        registry.Register(new EChartsWidget("Sales Chart", "on_chart_click", "bar", "{\"xAxis\": {\"type\": \"category\", \"data\": [\"Jan\", \"Feb\", \"Mar\"]}, \"yAxis\": {\"type\": \"value\"}, \"series\": [{\"data\": [100, 200, 150], \"type\": \"bar\"}]}"));
        // Register a server-side Clock widget template used by the SSE demo.
        // Specify a stream ID so the widget knows which SSE stream to subscribe to on the client.
        registry.Register(new ClockWidget("Server Clock", "clock_tick", "UTC", "default-stream"), "clock");
        // Register a server-side Weather widget template used for SSE weather updates demo.
        registry.Register(new WeatherWidget("Weather", "weather_update", "London", "weather-stream"), "weather");
    };
    bbqOptions.WidgetActionRegistryFactory = (sp, actionRegistry, handlerResolver) =>
    {

        // Register greeting action
        actionRegistry.RegisterHandler<GreetingAction, GreetingPayload, GreetingHandler>(handlerResolver);

        // Register feedback action
        actionRegistry.RegisterHandler<FeedbackAction, FeedbackPayload, FeedbackHandler>(handlerResolver);

        // Register ECharts click action (demonstrates custom widget integration)
        actionRegistry.RegisterHandler<EChartsClickAction, EChartsClickPayload, EChartsClickHandler>(handlerResolver);

        // Register clock tick action (demonstrates SSE widget integration)
        actionRegistry.RegisterHandler<ClockTickAction, ClockPayload, ClockTickHandler>(handlerResolver);

        // Register weather update action (demonstrates SSE widget integration)
        actionRegistry.RegisterHandler<WeatherUpdateAction, WeatherPayload, WeatherUpdateHandler>(handlerResolver);
    };
});

// Register triage + multi-turn agent system.
// DataQuery intent routes through a Researcher → Analyst → Summarizer pipeline;
// all other intents route to single-turn specialist agents.
services.AddClassifiedMultiTurnAgents();

// Register typed action handlers
services.AddScoped<GreetingHandler>();
services.AddScoped<FeedbackHandler>();
services.AddScoped<EChartsClickHandler>();
services.AddScoped<ClockTickHandler>();
services.AddScoped<WeatherUpdateHandler>();

// Register triage-aware chat service
//services.AddScoped<TriageAwareChatService>();

// Register sample clock publisher for SSE demo
services.AddSingleton<ClockPublisher>();

// Register sample weather publisher for SSE demo
services.AddSingleton<WeatherPublisher>();


var app = builder.Build();

// Configure the HTTP request pipeline
app.UseRouting();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", mode = "live" }));
app.UseDefaultFiles();
app.UseStaticFiles();

// Log startup information
var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
logger.LogInformation("=== BbQ.ChatWidgets Web API Sample ===");
logger.LogInformation("Chat API available at POST /api/chat/message");
logger.LogInformation("Widget actions available at POST /api/chat/action");
logger.LogInformation("React frontend served from wwwroot/");
logger.LogInformation("");
logger.LogInformation("Triage Agent System: Enabled");

// Log registered agents
using var scope = app.Services.CreateScope();
var agentRegistry = scope.ServiceProvider.GetRequiredService<IAgentRegistry>();
logger.LogInformation("Registered specialized agents:");
foreach (var agentName in agentRegistry.GetRegisteredAgents())
{
    logger.LogInformation($"  - {agentName}");
}

logger.LogInformation("User intent categories:");
logger.LogInformation("  - HelpRequest ? help-agent");
logger.LogInformation("  - DataQuery ? data-query-agent");
logger.LogInformation("  - ActionRequest ? action-agent");
logger.LogInformation("  - Feedback ? feedback-agent");
logger.LogInformation("  - Unknown ? help-agent (fallback)");

// Map BbQ.ChatWidgets endpoints
app.MapBbQChatEndpoints();

// Sample endpoints to start/stop a server-side clock that publishes to SSE streams
app.MapPost("/sample/clock/{streamId}/start", async (string streamId, ClockPublisher clock, ILoggerFactory lf) =>
{
    var logger = lf.CreateLogger("ClockPublisher");
    logger.LogInformation("Starting clock for {streamId}", streamId);
    await clock.StartAsync(streamId);
    return Results.Ok();
});

app.MapPost("/sample/clock/{streamId}/stop", async (string streamId, ClockPublisher clock, ILoggerFactory lf) =>
{
    var logger = lf.CreateLogger("ClockPublisher");
    logger.LogInformation("Stopping clock for {streamId}", streamId);
    await clock.StopAsync(streamId);
    return Results.Ok();
});

// Sample endpoints to start/stop weather publisher that publishes to SSE streams
app.MapPost("/sample/weather/{streamId}/start", async (string streamId, string? city, WeatherPublisher weather, ILoggerFactory lf) =>
{
    var logger = lf.CreateLogger("WeatherPublisher");
    logger.LogInformation("Starting weather publisher for {streamId}, city={city}", streamId, city ?? "London");
    await weather.StartAsync(streamId, city ?? "London");
    return Results.Ok();
});

app.MapPost("/sample/weather/{streamId}/stop", async (string streamId, WeatherPublisher weather, ILoggerFactory lf) =>
{
    var logger = lf.CreateLogger("WeatherPublisher");
    logger.LogInformation("Stopping weather publisher for {streamId}", streamId);
    await weather.StopAsync(streamId);
    return Results.Ok();
});

// Fallback to index.html for SPA routing
app.MapFallbackToFile("index.html");

app.Run();
