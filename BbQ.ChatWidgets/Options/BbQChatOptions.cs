using BbQ.ChatWidgets.Abstractions;
using Microsoft.Extensions.AI;

/// <summary>
/// Configuration options for BbQ ChatWidgets.
/// </summary>
/// <remarks>
/// This class holds all configuration settings for the BbQ ChatWidgets library.
/// It's registered as a singleton and passed to the <see cref="BbQ.ChatWidgets.Extensions.ServiceCollectionExtensions.AddBbQChatWidgets"/>
/// extension method via an optional configuration action.
/// </remarks>
public sealed class BbQChatOptions
{
    /// <summary>Expose reachable future steps for read-only rehearsal of generated workflows. Off by default.</summary>
    /// <remarks>Enable only when all possible prompts, hints and outcomes can be disclosed to the viewer.</remarks>
    public bool EnableWorkflowPreviews { get; set; }

    /// <summary>Gets or sets the maximum JSON request size in bytes, including chunked bodies.</summary>
    public int MaxRequestBodyBytes { get; set; } = 1024 * 1024;

    /// <summary>Gets or sets an optional authorization gate applied to every ChatWidgets request before its body is read.</summary>
    /// <remarks>The host must validate identity, thread/stream ownership and permissions. No authentication scheme is imposed by the library.</remarks>
    public Func<Microsoft.AspNetCore.Http.HttpContext, CancellationToken, ValueTask<bool>>? AuthorizeRequestAsync { get; set; }

    /// <summary>Gets the buffering, replay, and heartbeat settings for widget SSE streams.</summary>
    public BbQ.ChatWidgets.Options.WidgetSseOptions WidgetSse { get; } = new();

    /// <summary>
    /// Gets or sets how models emit widgets.
    /// </summary>
    /// <remarks>
    /// The default is <see cref="BbQ.ChatWidgets.Options.WidgetGenerationMode.StrictToolCall"/>.
    /// Strict tool mode requires a function-capable provider and
    /// function invocation middleware in the consuming application.
    /// </remarks>
    public BbQ.ChatWidgets.Options.WidgetGenerationMode WidgetGenerationMode { get; set; } =
        BbQ.ChatWidgets.Options.WidgetGenerationMode.StrictToolCall;

    /// <summary>
    /// Gets or sets whether strict widget generation rejects action identifiers
    /// that are not present in <see cref="IWidgetActionRegistry"/>.
    /// </summary>
    /// <remarks>
    /// Enabled by default for strict generation. Disable only when action routing
    /// is intentionally handled outside ChatWidgets.
    /// </remarks>
    public bool RequireRegisteredWidgetActions { get; set; } = true;

    /// <summary>Return a recoverable turn for unknown explicit actions before model invocation.</summary>
    public bool RejectUnknownWidgetActions { get; set; }

    /// <summary>
    /// In strict mode, require an emit_widgets decision before a text reply.
    /// An empty array explicitly means no widget is appropriate. Requires a provider
    /// supporting required tool choice (named when additional tools are present)
    /// and function invocation middleware.
    /// </summary>
    public bool RequireWidgetDecision { get; set; }

    /// <summary>
    /// Gets or sets the route prefix for chat widget API endpoints.
    /// </summary>
    /// <remarks>
    /// The route prefix is prepended to all chat widget endpoints.
    /// Default: "/api/chat"
    /// 
    /// This creates the following endpoints:
    /// - POST {RoutePrefix}/message: Send user messages
    /// - POST {RoutePrefix}/action: Handle widget actions
    /// 
    /// Example: Setting to "/api/v2/chat" creates endpoints:
    /// - POST /api/v2/chat/message
    /// - POST /api/v2/chat/action
    /// </remarks>
    public string? RoutePrefix { get; set; } = "/api/chat";

    /// <summary>
    /// Gets or sets the factory function for creating <see cref="IChatClient"/> instances.
    /// </summary>
    /// <remarks>
    /// This factory is called to create the chat client used for generating AI responses.
    /// If not provided, no default chat client is registered, and <see cref="BbQ.ChatWidgets.Services.ChatWidgetService"/>
    /// will fail if <see cref="IChatClient"/> is not otherwise available.
    /// 
    /// The factory receives the <see cref="IServiceProvider"/> allowing access to other
    /// registered services during chat client creation.
    /// 
    /// Example:
    /// <code>
    /// options.ChatClientFactory = sp => new OllamaChatClient(
    ///     new Uri("http://localhost:11434"),
    ///     "neural-chat:7b",
    ///     null
    /// );
    /// </code>
    /// </remarks>
    public Func<IServiceProvider, IChatClient>? ChatClientFactory { get; set; }

    /// <summary>
    /// Gets or sets the factory function for creating custom tool providers.
    /// </summary>
    /// <remarks>
    /// This factory allows providing a custom provider for AI tools that extend the chat widget functionality.
    /// If not provided, no additional AI tools beyond the standard widget tools are registered.
    /// 
    /// The factory receives the <see cref="IServiceProvider"/> allowing access to dependencies
    /// needed by the tool provider (databases, external services, configuration, etc.).
    /// 
    /// Custom tool providers can:
    /// - Register additional AI-callable tools
    /// - Integrate with domain-specific functionality
    /// - Access application state and services
    /// - Extend the AI assistant's capabilities
    /// 
    /// Example:
    /// <code>
    /// options.ToolProviderFactory = sp => new MyCustomToolProvider(
    ///     sp.GetRequiredService&lt;IDatabase&gt;(),
    ///     sp.GetRequiredService&lt;IConfiguration&gt;()
    /// );
    /// </code>
    /// </remarks>
    public Func<IServiceProvider, IAIToolsProvider>? ToolProviderFactory { get; set; }

    /// <summary>
    /// Gets or sets the factory function for creating custom AI instruction providers.
    /// </summary>
    /// <remarks>
    /// This factory allows providing custom system instructions or prompts for the AI model.
    /// If not provided, the AI assistant uses only the default widget-related instructions.
    /// 
    /// The factory receives the <see cref="IServiceProvider"/> allowing access to dependencies
    /// needed by the instruction provider (configuration, domain logic, etc.).
    /// 
    /// Custom instruction providers can:
    /// - Supply domain-specific system prompts
    /// - Customize AI behavior and tone
    /// - Add context-specific instructions
    /// - Integrate domain knowledge into the AI responses
    /// 
    /// Example:
    /// <code>
    /// options.AIInstructionProviderFactory = sp => new MyCustomInstructionProvider(
    ///     sp.GetRequiredService&lt;IConfiguration&gt;(),
    ///     sp.GetRequiredService&lt;IDomainService&gt;()
    /// );
    /// </code>
    /// </remarks>
    public Func<IServiceProvider, IAIInstructionProvider>? AIInstructionProviderFactory { get; set; }

    /// <summary>
    /// Gets or sets the default AI persona instructions.
    /// </summary>
    /// <remarks>
    /// This value defines a baseline persona that is prepended to system instructions
    /// for all conversations unless overridden at runtime.
    ///
    /// Runtime precedence is:
    /// 1. Request persona override
    /// 2. Thread persona override (persisted)
    /// 3. This default persona
    ///
    /// Set to null or empty to disable default persona behavior.
    /// </remarks>
    public string? DefaultPersona { get; set; }

    /// <summary>
    /// Gets or sets whether persona support is enabled.
    /// </summary>
    /// <remarks>
    /// Persona support is opt-in and disabled by default.
    /// When disabled:
    /// - Request persona overrides are rejected by HTTP endpoints.
    /// - Thread/default persona values are ignored by <see cref="BbQ.ChatWidgets.Services.ChatWidgetService"/>.
    ///
    /// Set this to true in <c>AddBbQChatWidgets</c> configuration to enable persona behavior.
    /// </remarks>
    public bool EnablePersona { get; set; } = false;

    /// <summary>
    /// Gets or sets the maximum allowed persona length for runtime persona overrides.
    /// </summary>
    /// <remarks>
    /// This guardrail reduces prompt-bloat abuse and excessive token usage from untrusted persona input.
    /// Default: 400 characters.
    /// </remarks>
    public int MaxPersonaLength { get; set; } = 400;

    /// <summary>
    /// Gets or sets whether persona input rejects disallowed control characters.
    /// </summary>
    /// <remarks>
    /// When enabled, persona values containing control characters (except tab/newline/carriage return)
    /// are rejected.
    /// Default: true.
    /// </remarks>
    public bool RejectPersonaControlCharacters { get; set; } = true;

    /// <summary>
    /// Gets or sets the factory function for creating custom widget tools providers.
    /// </summary>
    /// <remarks>
    /// This factory allows providing a custom provider for widget-specific AI tools.
    /// If not provided, the default widget tools (button, card, input, dropdown, slider, toggle, file upload)
    /// are automatically registered.
    /// 
    /// The factory receives the <see cref="IServiceProvider"/> allowing access to dependencies
    /// needed by the widget tools provider.
    /// 
    /// Custom widget tools providers can:
    /// - Override or extend the default widget tool definitions
    /// - Add validation or constraint logic for widget parameters
    /// - Customize the JSON schemas for widget tools
    /// - Register additional widget types beyond the standard set
    /// 
    /// Example:
    /// <code>
    /// options.WidgetToolsProviderFactory = sp => new MyCustomWidgetToolsProvider(
    ///     sp.GetRequiredService&lt;ILogger&lt;MyCustomWidgetToolsProvider&gt;&gt;()
    /// );
    /// </code>
    /// </remarks>
    public Func<IServiceProvider, IWidgetToolsProvider>? WidgetToolsProviderFactory { get; set; }


    /// <summary>
    /// Configures the widget registry for the chat options.
    /// </summary>
    /// <remarks>
    /// This action allows customizing the widget registry during the chat options configuration.
    /// </remarks>
    public Action<IWidgetRegistry>? WidgetRegistryConfigurator { get; set; }

    /// <summary>Supplies source-generated JSON contracts for application-defined widgets and values.</summary>
    public System.Text.Json.Serialization.Metadata.IJsonTypeInfoResolver? WidgetJsonTypeInfoResolver { get; set; }

    /// <summary>
    /// Configures the widget action registry for the chat options.
    /// </summary>
    /// <remarks>
    /// This action allows customizing the widget action registry during the chat options configuration.
    /// </remarks>
    public Action<IServiceProvider, IWidgetActionRegistry, IWidgetActionHandlerResolver>? WidgetActionRegistryFactory { get; set; }

    /// <summary>
    /// Gets or sets whether voice input/output support is enabled.
    /// </summary>
    /// <remarks>
    /// When <c>true</c>, the <c>POST {RoutePrefix}/voice/transcribe</c> endpoint is activated.
    /// Clients may submit audio blobs and receive a text transcript in return.
    ///
    /// The endpoint requires an <see cref="Microsoft.Extensions.AI.ISpeechToTextClient"/> to be
    /// registered in the DI container.  If the client is not registered the endpoint returns
    /// <c>501 Not Implemented</c>.
    ///
    /// Default: <c>false</c>.
    /// </remarks>
    public bool EnableVoice { get; set; } = false;

    /// <summary>
    /// Gets or sets the factory function for creating <see cref="Microsoft.Extensions.AI.ISpeechToTextClient"/> instances.
    /// </summary>
    /// <remarks>
    /// When <see cref="EnableVoice"/> is <c>true</c> and this factory is set, the produced client
    /// is registered as a singleton and used by the <c>/voice/transcribe</c> endpoint.
    /// </remarks>
#pragma warning disable MEAI001
    public Func<IServiceProvider, Microsoft.Extensions.AI.ISpeechToTextClient>? SpeechToTextClientFactory { get; set; }
#pragma warning restore MEAI001

    /// <summary>
    /// Gets or sets whether automatic chat history summarization is enabled.
    /// </summary>
    /// <remarks>
    /// When enabled, the system will automatically generate summaries of older
    /// conversation turns when the context window size is exceeded.
    /// Default: true
    /// 
    /// Summarization helps maintain relevant context while staying within
    /// token budget constraints for the AI model.
    /// </remarks>
    public bool EnableAutoSummarization { get; set; } = true;

    /// <summary>
    /// Gets or sets the threshold for triggering automatic summarization.
    /// </summary>
    /// <remarks>
    /// When the number of conversation turns exceeds this threshold,
    /// older turns will be summarized to reduce context size.
    /// Default: 15 turns
    /// 
    /// The system will keep the most recent turns and summarize older ones.
    /// This threshold should be set higher than the number of recent turns
    /// you want to keep in full detail.
    /// </remarks>
    public int SummarizationThreshold { get; set; } = 15;

    /// <summary>
    /// Gets or sets the number of recent turns to keep unsummarized.
    /// </summary>
    /// <remarks>
    /// The most recent N turns will always be sent in full to the AI,
    /// while older turns may be summarized.
    /// Default: 10 turns
    /// 
    /// This ensures the AI has immediate context from the recent conversation
    /// while older context is condensed into summaries.
    /// </remarks>
    public int RecentTurnsToKeep { get; set; } = 10;

    /// <summary>
    /// Validates the summarization configuration settings.
    /// </summary>
    /// <remarks>
    /// This method should be called after configuration to ensure that:
    /// - SummarizationThreshold is greater than RecentTurnsToKeep
    /// - Both values are positive
    /// 
    /// Invalid configuration can lead to incorrect summarization behavior.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the configuration is invalid.
    /// </exception>
    public void ValidateSummarizationSettings()
    {
        WidgetSse.Validate();
        if (EnableAutoSummarization)
        {
            if (SummarizationThreshold <= 0)
            {
                throw new InvalidOperationException($"SummarizationThreshold must be positive. Current value: {SummarizationThreshold}");
            }

            if (RecentTurnsToKeep <= 0)
            {
                throw new InvalidOperationException($"RecentTurnsToKeep must be positive. Current value: {RecentTurnsToKeep}");
            }

            if (SummarizationThreshold <= RecentTurnsToKeep)
            {
                throw new InvalidOperationException(
                    $"SummarizationThreshold ({SummarizationThreshold}) must be greater than RecentTurnsToKeep ({RecentTurnsToKeep}). " +
                    "Otherwise, there would be no turns to summarize.");
            }
        }

        if (MaxPersonaLength <= 0)
        {
            throw new InvalidOperationException($"MaxPersonaLength must be positive. Current value: {MaxPersonaLength}");
        }
    }
}
