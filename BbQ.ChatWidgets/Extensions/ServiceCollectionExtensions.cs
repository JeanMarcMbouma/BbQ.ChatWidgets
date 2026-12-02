using BbQ.ChatWidgets.Workflows;
using System.Text.Json;
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Agents;
using BbQ.ChatWidgets.Agents.Abstractions;
using BbQ.ChatWidgets.Endpoints;
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Options;
using BbQ.ChatWidgets.Services;
using BbQ.Outcome;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace BbQ.ChatWidgets.Extensions;

/// <summary>
/// Extension methods for registering and configuring BbQ ChatWidgets services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers BbQ ChatWidgets services in the dependency injection container.
    /// </summary>
    /// <remarks>
    /// This extension method configures all necessary services for chat widget functionality:
    /// - <see cref="BbQChatOptions"/>: Configuration options
    /// - <see cref="WidgetRegistry"/>: Widget type registry
    /// - <see cref="ChatWidgetService"/>: Main service orchestrator
    /// - <see cref="IWidgetHintParser"/>: Widget hint parser
    /// - <see cref="IWidgetToolsProvider"/>: Widget tools provider
    /// - <see cref="IChatWidgetRenderer"/>: Widget HTML renderer
    /// - <see cref="IThreadService"/>: Thread/conversation management
    /// - <see cref="IWidgetActionRegistry"/>: Action metadata registry
    /// - <see cref="IWidgetActionHandlerResolver"/>: Handler resolution service
    /// - <see cref="IChatClient"/>: Chat client (if factory provided)
    /// 
    /// Usage:
    /// <code>
    /// services.AddBbQChatWidgets(options => {
    ///     options.RoutePrefix = "/api/chat";
    ///     options.ChatClientFactory = sp => new MyCustomChatClient();
    /// });
    /// </code>
    /// </remarks>
    /// <param name="services">The service collection to register services with.</param>
    /// <param name="configure">Optional configuration action for <see cref="BbQChatOptions"/>.</param>
    /// <returns>The service collection for method chaining.</returns>
    public static IServiceCollection AddBbQChatWidgets(this IServiceCollection services, Action<BbQChatOptions>? configure = null)
    {
        var options = new BbQChatOptions();
        configure?.Invoke(options);

        // Validate summarization settings
        options.ValidateSummarizationSettings();
        PersonaGuardrails.ValidateOptions(options);

        services.AddSingleton(options);
        services.AddSingleton<IOptions<WidgetSseOptions>>(Microsoft.Extensions.Options.Options.Create(options.WidgetSse));
        services.AddSingleton<WidgetRegistry>();
#pragma warning disable MEAI001
        if (options.EnableVoice && options.SpeechToTextClientFactory is not null)
            services.AddSingleton(sp => options.SpeechToTextClientFactory(sp));
#pragma warning restore MEAI001

        services.AddSingleton<WidgetActionRegistry>();
        services.AddSingleton<GeneratedWorkflowSessions>();
        services.AddScoped<ChatWidgetService>();
        services.AddSingleton<IChatWidgetRenderer, Renderers.SsrWidgetRenderer>();
        services.AddSingleton<IThreadService, DefaultThreadService>();
        services.AddSingleton<IThreadPersonaStore, DefaultThreadPersonaStore>();
        services.AddSingleton<IWidgetHintParser, DefaultWidgetHintParser>();
        services.AddSingleton<IWidgetHintSanitizer, DefaultWidgetHintParser>();

        // Register action registry and handler resolver
        services.AddSingleton<IWidgetActionHandlerResolver, DefaultWidgetActionHandlerResolver>();

        if (options.ChatClientFactory is not null)
            services.AddSingleton(sp => options.ChatClientFactory(sp));

        if (options.ToolProviderFactory is not null)
            services.AddScoped(sp => options.ToolProviderFactory(sp));
        else
            services.AddScoped<IAIToolsProvider, DefaultAIToolsProvider>();

        if (options.AIInstructionProviderFactory is not null)
            services.AddScoped(sp => options.AIInstructionProviderFactory(sp));
        else
            services.AddScoped<IAIInstructionProvider, DefaultInstructionProvider>();

        if (options.WidgetToolsProviderFactory is not null)
            services.AddSingleton(sp => options.WidgetToolsProviderFactory(sp));
        else
            services.AddSingleton<IWidgetToolsProvider, DefaultWidgetToolsProvider>();

        // Register chat history summarizer (use TryAdd to allow custom implementations)
        services.TryAddSingleton<IChatHistorySummarizer, DefaultChatHistorySummarizer>();

        // Register event dispatcher (scoped to match ChatWidgetService)
        services.TryAddScoped<IAgentEventDispatcher, DefaultAgentEventDispatcher>();

        // Register Widget SSE service for server-side widget streams
        services.AddSingleton<IWidgetSseService, WidgetSseService>();
        services.AddSingleton<IStreamPayloadValidator, DefaultStreamPayloadValidator>();
        services.TryAddSingleton<WidgetStreamEventFactory>();
        services.TryAddSingleton(new WidgetSnapshotPolicy());

        services.AddSingleton<IWidgetRegistry>(sp =>
        {
            var registry = sp.GetRequiredService<WidgetRegistry>();

            // Apply widgets registered via AddWidget<TWidget>() (DI-friendly registration)
            var widgetOptions = sp.GetService<IOptions<WidgetRegistryOptions>>()?.Value;
            if (widgetOptions is { Widgets.Count: > 0 })
            {
                foreach (var (typeId, factory) in widgetOptions.Widgets)
                    registry.Register(factory(sp), typeId);
            }

            // Apply explicit configurator (kept for backward compatibility)
            options.WidgetRegistryConfigurator?.Invoke(registry);
            Serialization.SetCustomWidgetRegistry(registry, options.WidgetJsonTypeInfoResolver);
            return registry;
        });

        // Snapshot the fully configured registry into an immutable, canonical
        // schema catalogue. Consumers can use the same definitions for model
        // schemas, validation, documentation, and generated client contracts.
        services.AddSingleton<IWidgetSchemaCatalogue>(sp =>
            new WidgetSchemaCatalogue(sp.GetRequiredService<IWidgetRegistry>()));
        services.AddSingleton<IWidgetSemanticValidator, BuiltInWidgetSemanticValidator>();
        services.AddSingleton<IWidgetValidator, DefaultWidgetValidator>();

        services.AddSingleton<IWidgetActionRegistry>(sp =>
        {
            var registry = sp.GetRequiredService<WidgetActionRegistry>();
            var handlerResolver = sp.GetRequiredService<IWidgetActionHandlerResolver>();

            // Apply widget action handlers via AddWidgetActionHandler<TAction, TPayload, THandler>() (DI-friendly registration)
            var actionHandlersOptions = sp.GetService<IOptions<ActionHandlerOptions>>()?.Value;
            if (actionHandlersOptions is { Handlers.Count: > 0 })
            {
                foreach (var handler in actionHandlersOptions.Handlers)
                {
                    var metadata = handler(sp, registry);
                    handlerResolver.RegisterHandler(metadata.ActionName, metadata.HandlerType);
                }
            }
            options.WidgetActionRegistryFactory?.Invoke(sp, registry, handlerResolver);
            return registry;
        });

        return services;
    }

    /// <summary>
    /// Registers an <see cref="IAgentEventHandler"/> implementation so that it receives
    /// agent lifecycle events (thinking, triaging, agent started/completed, etc.).
    /// </summary>
    /// <typeparam name="THandler">The handler implementation type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="lifetime">
    /// The service lifetime. Defaults to <see cref="ServiceLifetime.Scoped"/>.
    /// </param>
    /// <returns>The service collection for method chaining.</returns>
    /// <remarks>
    /// Multiple handlers can be registered; they are invoked sequentially in registration order.
    ///
    /// Example:
    /// <code>
    /// services.AddBbQChatWidgets(options => { … });
    /// services.AddAgentEventHandler&lt;MyThinkingIndicatorHandler&gt;();
    /// </code>
    /// </remarks>
    public static IServiceCollection AddAgentEventHandler<THandler>(
        this IServiceCollection services,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where THandler : class, IAgentEventHandler
    {
        services.Add(new ServiceDescriptor(typeof(IAgentEventHandler), typeof(THandler), lifetime));
        return services;
    }


    /// <summary>
    /// Maps BbQ ChatWidgets API endpoints to the application.
    /// </summary>
    /// <remarks>
    /// This extension method registers middleware that handles three endpoints:
    /// - POST {routePrefix}/message: Send user messages and get AI responses with widgets
    /// - POST {routePrefix}/action: Handle widget-triggered actions
    /// - POST {routePrefix}/agent: Route through triage agent (if registered) or AgentDelegate
    /// - POST {routePrefix}/stream/message: Stream responses via Server-Sent Events (SSE)
    /// - POST {routePrefix}/stream/agent: Stream triage agent responses via Server-Sent Events (SSE)
    /// 
    /// The route prefix is configurable via <see cref="BbQChatOptions.RoutePrefix"/> (default: "/api/chat").
    /// 
    /// Request/Response format:
    /// - Content-Type: application/json
    /// - Serialization: camelCase JSON with custom serialization options
    /// 
    /// When a triage agent is registered via dependency injection (e.g., through AddTriageAgentSystem()),
    /// the /agent endpoint will automatically use it for intelligent request routing. If no triage agent
    /// is registered, it falls back to the AgentDelegate.
    /// 
    /// Streaming endpoints use Server-Sent Events (SSE) format:
    /// - Content-Type: text/event-stream
    /// - Each ChatTurn is sent as a separate event with "data: {json}" format
    /// - Final event includes complete ChatTurn with all widgets
    /// - Delta events flag intermediate updates with IsDelta = true
    /// 
    /// Usage:
    /// <code>
    /// app.MapBbQChatEndpoints();
    /// </code>
    /// </remarks>
    /// <param name="app">The application builder to map endpoints to.</param>
    /// <returns>The application builder for method chaining.</returns>
    public static IApplicationBuilder MapBbQChatEndpoints(this IApplicationBuilder app)
    {
        var options = app.ApplicationServices.GetRequiredService<BbQChatOptions>();
        var prefix = (options.RoutePrefix ?? "/api/chat").TrimEnd('/');

        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? string.Empty;
            Func<HttpContext, Task>? handler = null;
            if (context.Request.Method == HttpMethods.Post)
            {
                if (path == $"{prefix}/message") handler = HandleMessageRequest;
                else if (path == $"{prefix}/action") handler = HandleActionRequest;
                else if (path == $"{prefix}/agent") handler = HandleAgentRequest;
                else if (path == $"{prefix}/stream/message") handler = HandleStreamMessageRequest;
                else if (options.EnableVoice && path == $"{prefix}/voice/transcribe") handler = HandleVoiceTranscribeRequest;
            }

            if (path.StartsWith($"{prefix}/widgets/streams/", StringComparison.Ordinal) && path.EndsWith("/events", StringComparison.Ordinal))
            {
                if (context.Request.Method == HttpMethods.Get) handler = ctx => HandleWidgetStreamSubscribe(ctx, prefix);
                else if (context.Request.Method == HttpMethods.Post) handler = ctx => HandleWidgetStreamPublish(ctx, prefix);
            }

            if (handler is null)
            {
                await next();
                return;
            }

            if (options.AuthorizeRequestAsync is not null && !await options.AuthorizeRequestAsync(context, context.RequestAborted))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            try
            {
                await handler(context);
            }
            catch (JsonException) when (!context.Response.HasStarted)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await WriteJsonResponse(context, new ChatEndpointError("Request body must contain valid JSON."));
            }
            catch (BadHttpRequestException ex) when (!context.Response.HasStarted)
            {
                context.Response.StatusCode = ex.StatusCode;
                await WriteJsonResponse(context, new ChatEndpointError(ex.Message));
            }
        });

        return app;
    }

    private static async Task HandleAgentRequest(HttpContext context)
    {
        var options = context.RequestServices.GetRequiredService<BbQChatOptions>();

        try
        {

            // Reset stream position for multiple deserializations
            var metadata = await DeserializeRequest<Dictionary<string, object>>(context) ?? [];
            var serialization = JsonSerializer.Serialize(metadata, Serialization.Current);
            var payload = JsonSerializer.Deserialize<UserMessageDto>(serialization, Serialization.Current)
                ?? throw new InvalidOperationException("Failed to deserialize request payload.");

            payload = NormalizeAndValidateUserMessageDto(payload, options);

            // Reset stream position again for metadata deserialization

            var chatRequest = new ChatRequest(payload.ThreadId, context.RequestServices)
            {
                Metadata = metadata
            };

            // Store user message in metadata for triage agent consumption
            if (!string.IsNullOrWhiteSpace(payload.Message))
            {
                InterAgentCommunicationContext.SetUserMessage(chatRequest, payload.Message);
            }

            if (payload.Persona is not null)
            {
                InterAgentCommunicationContext.SetPersona(chatRequest, payload.Persona);
            }

            // Try to get a registered triage agent first, fall back to AgentDelegate
            var triageAgent = context.RequestServices.GetService<IAgent>();
            var outcome = triageAgent != null
                ? await triageAgent.InvokeAsync(chatRequest, context.RequestAborted)
                : await GetAgentDelegate(context.RequestServices).Invoke(chatRequest, context.RequestAborted);

            await outcome.Match(result =>
            {
                // Enrich the response with the agent pipeline trace when available (MultiTurnAgentOrchestrator)
                var agentCtx = BbQ.ChatWidgets.Agents.MultiTurnAgentOrchestrator.GetConversationContext(chatRequest);
                if (agentCtx is { Turns.Count: > 0 })
                {
                    var pipelineTurns = agentCtx.Turns
                        .Select(t => new AgentPipelineTurn(t.AgentName, t.Round, t.Content))
                        .ToList();

                    // Collect any response-level metadata (e.g. classification, routed agent)
                    IReadOnlyDictionary<string, object>? responseMeta = null;
                    if (result is BbQ.ChatWidgets.Agents.IHasMetadata metaHolder)
                        responseMeta = metaHolder.Metadata;

                    var enriched = new AgentChatResponse(
                        result.Role,
                        result.Content,
                        result.Widgets,
                        result.ThreadId,
                        responseMeta,
                        new AgentPipelineTrace(pipelineTurns));

                    return WriteJsonResponse(context, enriched);
                }

                return WriteJsonResponse(context, result);
            }, error =>
            {
                context.Response.StatusCode = 500;
                return context.Response.WriteAsync(JsonSerializer.Serialize(new { Error = error }));
            });
        }
        catch (ArgumentException ex)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync(ex.Message);
        }
    }

    private static async Task HandleStreamMessageRequest(HttpContext context)
    {
        try
        {
            var options = context.RequestServices.GetRequiredService<BbQChatOptions>();
            var dto = NormalizeAndValidateUserMessageDto(await DeserializeRequest<UserMessageDto>(context), options);
            var service = context.RequestServices.GetRequiredService<ChatWidgetService>();
            var ct = context.RequestAborted;

            context.Response.ContentType = "text/event-stream";
            context.Response.Headers["Cache-Control"] = "no-cache";
            context.Response.Headers["Connection"] = "keep-alive";

            await foreach (var turn in service.StreamResponseAsync(dto.Message, dto.ThreadId, dto.Persona, ct, dto.RequireWidgets))
            {
                var json = JsonSerializer.Serialize(turn, Serialization.Current.GetTypeInfo(turn.GetType()));
                await context.Response.WriteAsync($"data: {json}\n\n");
                await context.Response.Body.FlushAsync(ct);
            }
        }
        catch (ArgumentException ex)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync(ex.Message);
        }
    }

    private static AgentDelegate GetAgentDelegate(IServiceProvider serviceProvider)
    {
        return serviceProvider.GetRequiredService<AgentDelegate>();
    }

    /// <summary>
    /// Handles an incoming message request.
    /// </summary>
    /// <remarks>
    /// This method:
    /// 1. Deserializes the request body to <see cref="UserMessageDto"/>
    /// 2. Calls <see cref="ChatWidgetService.RespondAsync(string, string?, string?, CancellationToken, bool)"/>
    /// 3. Serializes the response back to JSON
    /// </remarks>
    private static async Task HandleMessageRequest(HttpContext context)
    {
        try
        {
            var options = context.RequestServices.GetRequiredService<BbQChatOptions>();
            var dto = NormalizeAndValidateUserMessageDto(await DeserializeRequest<UserMessageDto>(context), options);
            var service = context.RequestServices.GetRequiredService<ChatWidgetService>();
            var ct = context.RequestAborted;

            var turn = await service.RespondAsync(dto.Message, dto.ThreadId, dto.Persona, ct, dto.RequireWidgets);
            await WriteJsonResponse(context, turn);
        }
        catch (ArgumentException ex)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync(ex.Message);
        }
    }

    /// <summary>
    /// Handles an incoming action request.
    /// </summary>
    /// <remarks>
    /// This method:
    /// 1. Deserializes the request body to <see cref="WidgetActionDto"/>
    /// 2. Calls <see cref="ChatWidgetService.HandleActionAsync"/>
    /// 3. Serializes the response back to JSON
    /// </remarks>
    private static async Task HandleActionRequest(HttpContext context)
    {
        var dto = await DeserializeRequest<WidgetActionRequest>(context);
        if (dto.Payload.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null or JsonValueKind.Undefined))
            throw new JsonException("Action payload must be a JSON object.");
        var ct = context.RequestAborted;

        if (string.IsNullOrWhiteSpace(dto.Action))
            throw new BadHttpRequestException("Action cannot be empty.", StatusCodes.Status400BadRequest);

        var service = context.RequestServices.GetRequiredService<ChatWidgetService>();
        var turn = await service.HandleJsonActionAsync(dto.Action, dto.Payload, dto.ThreadId, context.RequestServices, ct);
        await WriteJsonResponse(context, turn);
    }

    private static async Task HandleVoiceTranscribeRequest(HttpContext context)
    {
#pragma warning disable MEAI001
        var speechClient = context.RequestServices.GetService<Microsoft.Extensions.AI.ISpeechToTextClient>();
#pragma warning restore MEAI001
        if (speechClient is null)
        {
            context.Response.StatusCode = StatusCodes.Status501NotImplemented;
            await context.Response.WriteAsync(
                "Voice transcription is not available. Register an ISpeechToTextClient in the DI container " +
                "via BbQChatOptions.SpeechToTextClientFactory.");
            return;
        }

        IFormFile? audioFile = null;
        try
        {
            if (!context.Request.HasFormContentType)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsync("Request must be multipart/form-data with an 'audio' field.");
                return;
            }

            var form = await context.Request.ReadFormAsync(context.RequestAborted);
            audioFile = form.Files.GetFile("audio");
            if (audioFile is null || audioFile.Length == 0)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsync("No 'audio' file found in form data.");
                return;
            }
        }
        catch (Exception ex)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync($"Failed to read audio file from request: {ex.Message}");
            return;
        }

        await using var audioStream = audioFile.OpenReadStream();

#pragma warning disable MEAI001
        var transcription = await speechClient.GetTextAsync(audioStream, cancellationToken: context.RequestAborted);
#pragma warning restore MEAI001

        await WriteJsonResponse(context, new ChatVoiceTranscript(transcription.Text));
    }

    private static async Task HandleWidgetStreamSubscribe(HttpContext context, string prefix)
    {
        var svc = context.RequestServices.GetRequiredService<IWidgetSseService>();

        // path: {prefix}/widgets/streams/{streamId}/events
        var segments = context.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        // find streamId at last-1 position
        if (segments.Length < 4)
        {
            context.Response.StatusCode = 400;
            await context.Response.WriteAsync("Invalid stream path");
            return;
        }

        var streamId = segments[^2];
        await svc.SubscribeAsync(streamId, context, context.RequestAborted);
    }

    private static async Task HandleWidgetStreamPublish(HttpContext context, string prefix)
    {
        var svc = context.RequestServices.GetRequiredService<IWidgetSseService>();
        var validation = context.RequestServices.GetRequiredService<IStreamPayloadValidator>();

        var segments = context.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (segments.Length < 4)
        {
            context.Response.StatusCode = 400;
            await context.Response.WriteAsync("Invalid stream path");
            return;
        }

        var streamId = segments[^2];

        var body = await ReadRequestBodyAsync(context);
        if (string.IsNullOrWhiteSpace(body))
        {
            context.Response.StatusCode = 400;
            await context.Response.WriteAsync("Empty payload");
            return;
        }

        // Accept arbitrary JSON message and forward
        var obj = JsonSerializer.Deserialize(body, Serialization.GetContract<object>());
        await svc.PublishAsync(streamId, obj ?? WidgetJsonContext.EmptyObject, validation);

        context.Response.StatusCode = 202;
        await context.Response.WriteAsync("Published");
    }

    /// <summary>
    /// Deserializes the HTTP request body to the specified type.
    /// </summary>
    /// <typeparam name="T">The type to deserialize to.</typeparam>
    /// <param name="context">The HTTP context.</param>
    /// <returns>The deserialized object.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown if the request body cannot be deserialized to the specified type.
    /// </exception>
    private static async Task<T> DeserializeRequest<T>(HttpContext context)
    {
        var body = await ReadRequestBodyAsync(context);
        return JsonSerializer.Deserialize(body, Serialization.GetContract<T>())
            ?? throw new BadHttpRequestException("Request body cannot be null.", StatusCodes.Status400BadRequest);
    }

    private static async Task<string> ReadRequestBodyAsync(HttpContext context)
    {
        var limit = context.RequestServices.GetRequiredService<BbQChatOptions>().MaxRequestBodyBytes;
        if (limit <= 0) throw new InvalidOperationException("MaxRequestBodyBytes must be positive.");
        if (context.Request.ContentLength > limit)
            throw new BadHttpRequestException("Request body is too large.", StatusCodes.Status413PayloadTooLarge);

        using var body = new MemoryStream();
        var buffer = new byte[8192];
        int count;
        while ((count = await context.Request.Body.ReadAsync(buffer, context.RequestAborted)) > 0)
        {
            if (body.Length + count > limit)
                throw new BadHttpRequestException("Request body is too large.", StatusCodes.Status413PayloadTooLarge);
            await body.WriteAsync(buffer.AsMemory(0, count), context.RequestAborted);
        }

        return System.Text.Encoding.UTF8.GetString(body.GetBuffer(), 0, (int)body.Length);
    }

    private static UserMessageDto NormalizeAndValidateUserMessageDto(UserMessageDto dto, BbQChatOptions options)
    {
        if (string.IsNullOrWhiteSpace(dto.Message))
        {
            throw new ArgumentException("Message cannot be empty.", nameof(dto.Message));
        }

        if (!options.EnablePersona && dto.Persona is not null)
        {
            throw new ArgumentException("Persona support is disabled. Enable BbQChatOptions.EnablePersona to use persona overrides.", nameof(dto.Persona));
        }

        try
        {
            var normalizedPersona = PersonaGuardrails.NormalizeIncoming(dto.Persona, options, nameof(dto.Persona));
            return dto with
            {
                Persona = normalizedPersona,
                Message = dto.Message.Trim()
            };
        }
        catch (ArgumentException ex)
        {
            throw new ArgumentException(ex.Message, nameof(dto.Persona));
        }
    }

    /// <summary>
    /// Writes a JSON response to the HTTP context.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <param name="data">The object to serialize as JSON.</param>
    private static async Task WriteJsonResponse(HttpContext context, object data)
    {
        context.Response.ContentType = "application/json";
        var json = JsonSerializer.Serialize(data, Serialization.GetContract<object>());
        await context.Response.WriteAsync(json);
    }
}
