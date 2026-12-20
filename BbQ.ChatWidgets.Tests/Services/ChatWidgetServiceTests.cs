using System.Text.Json;
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Agents;
using BbQ.ChatWidgets.Agents.Abstractions;
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Options;
using BbQ.ChatWidgets.Services;
using BbQ.MockLite;
using Microsoft.Extensions.AI;
using Xunit;

namespace BbQ.ChatWidgets.Tests.Services;

/// <summary>
/// Tests for ChatWidgetService message processing and widget integration.
/// </summary>
public class ChatWidgetServiceTests
{
    private readonly MockChatClient mockChat = new();
    private readonly Mock<IWidgetHintParser> mockWidgetHintParser = new();
    private readonly Mock<IWidgetHintSanitizer> mockWidgetHintSanitizer = new();
    private readonly Mock<IWidgetToolsProvider> mockToolsProvider = new();
    private readonly Mock<IAIToolsProvider> mockAIToolsProvider = new();
    private readonly Mock<IThreadService> mockThreadService = new();
    private readonly Mock<IThreadPersonaStore> mockThreadPersonaStore = new();
    private readonly Mock<IAIInstructionProvider> mockAIInstructionsProvider = new();
    private readonly Mock<IWidgetActionRegistry> mockActionRegistry = new();
    private readonly Mock<IWidgetActionHandlerResolver> mockHandlerResolver = new();
    private readonly Mock<IChatHistorySummarizer> mockHistorySummarizer = new();
    private readonly Mock<IAgentEventDispatcher> mockEventDispatcher = new();
    private readonly BbQChatOptions options = new() { WidgetGenerationMode = WidgetGenerationMode.EmbeddedMarkupLegacy };

    private readonly ChatWidgetService chatWidgetService;

    public ChatWidgetServiceTests()
    {
        mockEventDispatcher.Setup(d => d.DispatchAsync(It.IsAny<AgentEvent>(), It.IsAny<CancellationToken>()), () => Task.CompletedTask);
        chatWidgetService = CreateService();
    }

    private ChatWidgetService CreateService(IWidgetSchemaCatalogue? catalogue = null, IThreadService? threads = null,
        BbQ.ChatWidgets.Workflows.GeneratedWorkflowSessions? sessions = null) => new(
            mockChat,
            mockWidgetHintParser.Object,
            mockWidgetHintSanitizer.Object,
            mockToolsProvider.Object,
            mockAIToolsProvider.Object,
            threads ?? mockThreadService.Object,
            mockThreadPersonaStore.Object,
            mockAIInstructionsProvider.Object,
            mockActionRegistry.Object,
            mockHandlerResolver.Object,
            mockHistorySummarizer.Object,
            mockEventDispatcher.Object,
            options,
            catalogue, workflowSessions: sessions);

    private void SetupBasicConversationFlow()
    {
        mockThreadService.Setup(ts => ts.ThreadExists(It.IsAny<string>()), () => true);
        mockThreadService
            .Setup(ts => ts.AppendMessageToThread(It.IsAny<string>(), It.IsAny<ChatTurn>()), () => new ChatMessages([new ChatTurn(ChatRole.User, "Hello")]));

        mockToolsProvider.Setup(tp => tp.GetTools(), () => []);
        mockAIToolsProvider.Setup(tp => tp.GetAITools(), () => []);
        mockThreadPersonaStore.Setup(ps => ps.GetPersona(It.IsAny<string>()), () => null);
        mockAIInstructionsProvider.Setup(ip => ip.GetInstructions(), () => "Base instructions");
    }

    [Fact]
    public async Task UnknownActionUsesConversationByDefault()
    {
        SetupBasicConversationFlow();
        mockChat.ResponseText = "legacy response";
        mockWidgetHintParser.Setup(p => p.Parse(It.IsAny<string>()), () => ("legacy response", []));
        await chatWidgetService.HandleActionAsync("old-action", new Dictionary<string, object?>(), "thread", null!);
        Assert.Equal(1, mockChat.ResponseCalls);
    }

    [Fact]
    public async Task RespondAsync_CreatesThreadIfNotExists()
    {
        // Arrange

        mockThreadService.Setup(ts => ts.ThreadExists(It.IsAny<string>()), () => false);
        mockThreadService.Setup(ts => ts.CreateThread(), () => "thread-123");
        mockThreadService
            .Setup(ts => ts.AppendMessageToThread(
                It.IsAny<string>(),
                It.IsAny<ChatTurn>()),
                () => new ChatMessages([new ChatTurn(ChatRole.User, "Hello")]));

        mockToolsProvider.Setup(tp => tp.GetTools(), () => []);
        mockAIToolsProvider.Setup(tp => tp.GetAITools(), () => []);

        // Act
        var result = await chatWidgetService.RespondAsync("Hello", threadId: null);

        // Assert
        mockThreadService.Verify(ts => ts.CreateThread(), Times.Once);
    }

    [Fact]
    public async Task RespondAsync_UsesExistingThread()
    {
        // Arrange
        SetupBasicConversationFlow();
        mockThreadService.Setup(ts => ts.ThreadExists("thread-123"), () => true);


        // Act
        var result = await chatWidgetService.RespondAsync("Hello", threadId: "thread-123");

        // Assert
        mockThreadService.Verify(ts => ts.CreateThread(), Times.Never);
    }

    [Fact]
    public async Task RespondAsync_AppendsMessageToThread()
    {
        // Arrange
        SetupBasicConversationFlow();


        // Act
        await chatWidgetService.RespondAsync("Test message", threadId: "thread-123");

        // Assert
        mockThreadService.Verify(
            ts => ts.AppendMessageToThread(
                It.IsAny<string>(),
                It.Matches<ChatTurn>(ct => ct.Content == "Test message" && ct.Role == ChatRole.User)),
            Times.Exactly(2));
    }

    [Fact]
    public async Task RespondAsync_ProvidesTool()
    {
        // Arrange
        mockThreadService.Setup(ts => ts.ThreadExists(It.IsAny<string>()), () => true);
        mockThreadService
            .Setup(ts => ts.AppendMessageToThread(It.IsAny<string>(), It.IsAny<ChatTurn>()), () => new ChatMessages([new ChatTurn(ChatRole.User, "Hello")]));

        var tools = new List<WidgetTool> { new(new ButtonWidget("test", "Test tool")) };
        mockToolsProvider.Setup(tp => tp.GetTools(), () => tools);
        mockAIToolsProvider.Setup(tp => tp.GetAITools(), () => tools);
        mockAIInstructionsProvider.Setup(ip => ip.GetInstructions(), () => "Base instructions");
        mockThreadPersonaStore.Setup(ps => ps.GetPersona(It.IsAny<string>()), () => null);

        // Act
        await chatWidgetService.RespondAsync("Test", threadId: "thread-123");

        // Assert

        mockAIToolsProvider.Verify(
            c => c.GetAITools(),
            Times.Once);
    }

    [Fact]
    public async Task RespondAsync_StrictMode_ProvidesOnlySchemaConstrainedWidgetEmissionTool()
    {
        SetupBasicConversationFlow();
        options.WidgetGenerationMode = WidgetGenerationMode.StrictToolCall;
        var service = CreateService(new WidgetSchemaCatalogue(new WidgetRegistry()));

        await service.RespondAsync("Show an approval button", threadId: "thread-123");

        var chatOptions = Assert.IsType<ChatOptions>(mockChat.LastChatOptions);
        var emissionTool = Assert.Single(chatOptions.Tools!, tool => tool.Name == EmitWidgetsAIFunction.FunctionName);
        var declaration = Assert.IsAssignableFrom<AIFunctionDeclaration>(emissionTool);
        Assert.Equal(JsonValueKind.Object, declaration.JsonSchema.ValueKind);
        Assert.True(Assert.IsType<bool>(declaration.AdditionalProperties["strict"]));
        Assert.DoesNotContain(chatOptions.Tools!, tool => tool.Name == "get_widget_tools");
    }

    [Fact]
    public async Task RequiredDecision_UsesRequiredToolModeAndAllowsExplicitEmptyDecision()
    {
        SetupBasicConversationFlow();
        options.WidgetGenerationMode = WidgetGenerationMode.StrictToolCall;
        options.RequireWidgetDecision = true;
        await CreateService(new WidgetSchemaCatalogue(new WidgetRegistry())).RespondAsync("Hello", "thread-123");
        var settings = mockChat.LastChatOptions!;
        Assert.Equal(ChatToolMode.RequireAny, settings.ToolMode);
        var tool = Assert.IsAssignableFrom<AIFunctionDeclaration>(Assert.Single(settings.Tools!));
        Assert.Equal(0, tool.JsonSchema.GetProperty("properties").GetProperty("widgets").GetProperty("minItems").GetInt32());
    }

    [Theory]
    [InlineData(null, "not_called", 0)]
    [InlineData("[]", "none", 0)]
    [InlineData("[{\"type\":\"button\",\"label\":\"Hello\",\"action\":\"greet\"}]", "emitted", 1)]
    [InlineData("[{\"type\":\"invented\"}]", "rejected", 0)]
    public async Task StrictOutcome_ReportsActualToolResultDespiteAssistantClaim(string? emission, string status, int count)
    {
        SetupBasicConversationFlow();
        options.WidgetGenerationMode = WidgetGenerationMode.StrictToolCall;
        options.RequireWidgetDecision = true;
        options.RequireRegisteredWidgetActions = false;
        mockChat.EmissionJson = emission;
        var threads = new DefaultThreadService();
        var service = CreateService(new WidgetSchemaCatalogue(new WidgetRegistry()), threads);
        var turn = await service.RespondAsync("Show a widget", threads.CreateThread());
        Assert.Equal(status, turn.WidgetGeneration!.Status);
        Assert.Equal(count, turn.Widgets!.Count);
        if (status == "rejected") Assert.NotEmpty(turn.WidgetGeneration.Diagnostics!);
    }

    [Theory]
    [InlineData("{\"content\":\"Hello\",\"widgets\":[{\"type\":\"button\",\"label\":\"Hello\",\"action\":\"greet\"}]}", true, "emitted", 1)]
    [InlineData("{\"content\":\"Hello\",\"widgets\":[]}", false, "none", 0)]
    [InlineData("{\"content\":\"Hello\",\"widgets\":[]}", true, "rejected", 0)]
    [InlineData("not JSON", true, "rejected", 0)]
    public async Task StructuredResponse_ValidatesWidgetsAndEnforcesExplicitRequirement(string response, bool required, string status, int count)
    {
        SetupBasicConversationFlow();
        options.WidgetGenerationMode = WidgetGenerationMode.StructuredResponse;
        options.RequireRegisteredWidgetActions = false;
        mockChat.ResponseText = response;
        var threads = new DefaultThreadService();
        var service = CreateService(new WidgetSchemaCatalogue(new WidgetRegistry()), threads);
        var turn = await service.RespondAsync("Hello", threads.CreateThread(), null, default, requireWidgets: required);
        Assert.Equal(status, turn.WidgetGeneration!.Status);
        Assert.Equal(count, turn.Widgets!.Count);
        Assert.Equal(status == "rejected" ? 2 : 1, mockChat.ResponseCalls);
        Assert.Empty(mockChat.LastChatOptions!.Tools!);
        var format = Assert.IsType<ChatResponseFormatJson>(mockChat.LastChatOptions.ResponseFormat);
        Assert.Equal(required ? 1 : 0, format.Schema!.Value.GetProperty("properties").GetProperty("widgets").GetProperty("minItems").GetInt32());
        Assert.DoesNotContain("\"widgets\"", turn.Content);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StructuredWorkflow_RepairsInvalidDestinationOnce(bool stream)
    {
        SetupBasicConversationFlow();
        options.WidgetGenerationMode = WidgetGenerationMode.StructuredResponse;
        const string invalid = """
            {"content":"Draft.","widgets":[{"type":"workflow","label":"Review","action":"start_workflow","steps":[
              {"content":"Ready?","choices":[{"label":"Continue","next":4}]},{"content":"Done","choices":[]}]}]}
            """;
        mockChat.ResponseText = invalid;
        mockChat.RepairResponse = invalid.Replace("\"next\":4", "\"next\":1", StringComparison.Ordinal);
        var threads = new DefaultThreadService();
        var thread = threads.CreateThread();
        var service = CreateService(new WidgetSchemaCatalogue(new WidgetRegistry()), threads);
        ChatTurn turn;
        if (stream)
        {
            var turns = new List<ChatTurn>();
            await foreach (var update in service.StreamResponseAsync("Start review", thread))
                turns.Add(update);
            turn = Assert.Single(turns);
        }
        else
        {
            turn = await service.RespondAsync("Start review", thread);
        }

        Assert.Equal("emitted", turn.WidgetGeneration!.Status);
        Assert.Empty(turn.Widgets!);
        Assert.Single(turn.Workflows!);
        Assert.Equal(stream ? 1 : 2, mockChat.ResponseCalls);
        Assert.Contains("/widgets/0/steps/0/choices/0/next", mockChat.LastRequestMessages!.Last().Text);
        Assert.Equal(2, threads.GetMessage(thread).Turns.Count);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ModelAuthoredWorkflow_StartsAndEvaluatesActionsAcrossRequests(bool stream, bool preview)
    {
        SetupBasicConversationFlow();
        const string graph = """
            [{"type":"workflow","label":"Review","action":"start_workflow","steps":[
              {"content":"Approve the draft?","hint":"Review the wording first.","choices":[
                {"label":"Approve","next":1},{"label":"Return","next":2,"inputLabel":"Reason"}]},
              {"content":"Approved.","choices":[]},{"content":"Returned.","choices":[]}]}]
            """;
        options.WidgetGenerationMode = stream ? WidgetGenerationMode.StructuredResponse : WidgetGenerationMode.StrictToolCall;
        options.EnableWorkflowPreviews = preview;
        mockChat.EmissionJson = graph;
        mockChat.ResponseText = """{"content":"Review requested.","widgets":""" + graph + "}";
        using var sessions = new BbQ.ChatWidgets.Workflows.GeneratedWorkflowSessions();
        var threads = new DefaultThreadService();
        var catalogue = new WidgetSchemaCatalogue(new WidgetRegistry());
        var service = CreateService(catalogue, threads, sessions);
        var id = threads.CreateThread();
        ChatTurn? first = null;
        if (stream)
        {
            await foreach (var turn in service.StreamResponseAsync("Guide me through reviewing a draft", id))
                first = turn;
        }
        else
            first = await service.RespondAsync("Guide me through reviewing a draft", id);

        Assert.NotNull(first);
        Assert.Equal("emitted", first.WidgetGeneration!.Status);
        Assert.Empty(first.Widgets!);
        var step = Assert.Single(first.Workflows!);
        Assert.Equal(preview, step.Preview is not null);
        Assert.Equal("Review the wording first.", step.Hint);
        Assert.Equal(1, step.StepNumber);
        Assert.Equal(2, step.Choices.Count);
        var approve = step.Choices[0];
        var form = step.Choices[1];
        Assert.Null(approve.InputLabel);
        Assert.Equal("Reason", form.InputLabel);
        options.RejectUnknownWidgetActions = true;
        var actions = CreateService(catalogue, threads, sessions);
        var other = await actions.HandleActionAsync(approve.Action, new Dictionary<string, object?>(), threads.CreateThread(), null!);
        Assert.Empty(Assert.Single(other.Workflows!).Choices);
        Assert.Equal(0, Assert.Single(other.Workflows!).StepNumber);
        var retry = await actions.HandleActionAsync(form.Action, new Dictionary<string, object?>(), id, null!);
        var same = Assert.Single(retry.Workflows!);
        Assert.Equal(step.Id, same.Id);
        Assert.Equal(1, same.StepNumber);
        Assert.Equal(2, same.Choices.Count);
        Assert.NotNull(same.Error);
        var result = await actions.HandleActionAsync(form.Action,
            new Dictionary<string, object?> { ["answer"] = JsonSerializer.SerializeToElement("Update the date") }, id, null!);
        Assert.Equal("Returned.", result.Content);
        Assert.Empty(result.Widgets!);
        var terminal = Assert.Single(result.Workflows!);
        Assert.Equal(step.Id, terminal.Id);
        Assert.Equal(2, terminal.StepNumber);
        Assert.Empty(terminal.Choices);
        Assert.Null(threads.GetMessage(id).Turns[^1].Workflows);
        var count = threads.GetMessage(id).Turns.Count;
        await actions.HandleActionAsync(approve.Action, new Dictionary<string, object?>(), id, null!);
        Assert.Equal(count, threads.GetMessage(id).Turns.Count);
    }

    [Fact]
    public async Task ModelAuthoredWorkflow_RejectsInvalidDestinationBeforeStarting()
    {
        SetupBasicConversationFlow();
        options.WidgetGenerationMode = WidgetGenerationMode.StrictToolCall;
        mockChat.EmissionJson = """
            [{"type":"workflow","label":"Review","action":"start_workflow","steps":[
              {"content":"Ready?","choices":[{"label":"Continue","next":9}]},{"content":"Done","choices":[]}]}]
            """;
        var threads = new DefaultThreadService();
        var result = await CreateService(new WidgetSchemaCatalogue(new WidgetRegistry()), threads)
            .RespondAsync("Start review", threads.CreateThread());
        Assert.Equal("rejected", result.WidgetGeneration!.Status);
        Assert.Empty(result.Widgets!);
    }

    [Fact]
    public async Task StructuredStreaming_BuffersJsonAndReturnsOnlyValidatedFinalTurn()
    {
        SetupBasicConversationFlow();
        options.WidgetGenerationMode = WidgetGenerationMode.StructuredResponse;
        options.RequireRegisteredWidgetActions = false;
        mockChat.ResponseText = """{"content":"Hello","widgets":[{"type":"button","label":"Hello","action":"greet"}]}""";
        var threads = new DefaultThreadService();
        var service = CreateService(new WidgetSchemaCatalogue(new WidgetRegistry()), threads);
        var turns = new List<ChatTurn>();
        await foreach (var turn in service.StreamResponseAsync("Show a button", threads.CreateThread(), null, default, requireWidgets: true))
            turns.Add(turn);
        var final = Assert.Single(turns);
        Assert.Equal("Hello", final.Content);
        Assert.Equal("emitted", final.WidgetGeneration!.Status);
        Assert.Single(final.Widgets!);
    }

    [Fact]
    public async Task RespondAsync_PersonaOverride_PersistsAndPrependsInstructions()
    {
        // Arrange
        SetupBasicConversationFlow();
        options.EnablePersona = true;

        // Act
        await chatWidgetService.RespondAsync("Hello", "thread-123", "Friendly pirate");

        // Assert
        Assert.NotNull(mockChat.LastChatOptions);
        Assert.Contains("Friendly pirate", mockChat.LastChatOptions!.Instructions);
        Assert.Contains("Base instructions", mockChat.LastChatOptions.Instructions);
    }

    [Fact]
    public async Task RespondAsync_UsesThreadPersona_WhenRequestPersonaIsNotProvided()
    {
        // Arrange
        SetupBasicConversationFlow();
        options.EnablePersona = true;
        mockThreadPersonaStore.Setup(ps => ps.GetPersona("thread-123"), () => "Helpful teacher");

        // Act
        await chatWidgetService.RespondAsync("Hello", "thread-123");

        // Assert
        Assert.NotNull(mockChat.LastChatOptions);
        Assert.Contains("Helpful teacher", mockChat.LastChatOptions!.Instructions);
    }

    [Fact]
    public async Task RespondAsync_UsesDefaultPersona_WhenNoRequestOrThreadPersona()
    {
        // Arrange
        SetupBasicConversationFlow();
        options.EnablePersona = true;
        options.DefaultPersona = "Concise architect";

        // Act
        await chatWidgetService.RespondAsync("Hello", "thread-123");

        // Assert
        Assert.NotNull(mockChat.LastChatOptions);
        Assert.Contains("Concise architect", mockChat.LastChatOptions!.Instructions);
    }

    [Fact]
    public async Task RespondAsync_EmptyPersonaOverride_ClearsThreadPersona()
    {
        // Arrange
        SetupBasicConversationFlow();
        options.EnablePersona = true;
        options.DefaultPersona = "Default advisor";

        // Act
        await chatWidgetService.RespondAsync("Hello", "thread-123", "   ");

        // Assert
        Assert.NotNull(mockChat.LastChatOptions);
        Assert.Contains("Default advisor", mockChat.LastChatOptions!.Instructions);
    }

    [Fact]
    public async Task RespondAsync_TooLongPersonaOverride_ThrowsArgumentException()
    {
        // Arrange
        SetupBasicConversationFlow();
        options.EnablePersona = true;
        options.MaxPersonaLength = 10;

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            chatWidgetService.RespondAsync("Hello", "thread-123", "this persona is way too long"));
    }

    [Fact]
    public async Task RespondAsync_PersonaOverrideWithControlCharacters_ThrowsArgumentException()
    {
        // Arrange
        SetupBasicConversationFlow();
        options.EnablePersona = true;

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            chatWidgetService.RespondAsync("Hello", "thread-123", "safe\u0001persona"));
    }

    [Fact]
    public async Task RespondAsync_WhenPersonaDisabled_PersonaOverrideThrows()
    {
        // Arrange
        SetupBasicConversationFlow();
        options.EnablePersona = false;

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            chatWidgetService.RespondAsync("Hello", "thread-123", "Friendly pirate"));
    }

    [Fact]
    public async Task RespondAsync_WhenPersonaDisabled_DefaultPersonaIsIgnored()
    {
        // Arrange
        SetupBasicConversationFlow();
        options.EnablePersona = false;
        options.DefaultPersona = "Concise architect";

        // Act
        await chatWidgetService.RespondAsync("Hello", "thread-123");

        // Assert
        Assert.NotNull(mockChat.LastChatOptions);
        Assert.Equal("Base instructions", mockChat.LastChatOptions!.Instructions);
    }
}


class MockChatClient : IChatClient
{
    public string? EmissionJson { get; set; }
    public string? ResponseText { get; set; }
    public ChatOptions? LastChatOptions { get; private set; }
    public string? RepairResponse { get; set; }
    public int ResponseCalls { get; private set; }
    public IReadOnlyList<ChatMessage>? LastRequestMessages { get; private set; }
    private bool hasStreamed;

    public void Dispose()
    {
        throw new NotImplementedException();
    }

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        LastChatOptions = options;
        ResponseCalls++;
        LastRequestMessages = messages.ToArray();
        if (EmissionJson is not null)
        {
            var tool = options!.Tools!.OfType<AIFunction>().Single(item => item.Name == EmitWidgetsAIFunction.FunctionName);
            await tool.InvokeAsync(new AIFunctionArguments { ["widgets"] = JsonSerializer.Deserialize<JsonElement>(EmissionJson) }, cancellationToken);
        }
        var input = @"This is a widget: <widget>{""type"":""input"",""label"":""Email"",""action"":""email"",""placeholder"":""user@example.com"",""maxLength"":100}</widget>";

        return new ChatResponse([new ChatMessage(ChatRole.Assistant, ((hasStreamed || ResponseCalls > 1) ? RepairResponse : null) ?? ResponseText ?? input)]);
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        return null;
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        LastChatOptions = options;
        hasStreamed = true;
        var text = ResponseText ?? "Hello";
        await Task.Yield();
        yield return new ChatResponseUpdate(ChatRole.Assistant, text[..(text.Length / 2)]);
        yield return new ChatResponseUpdate(ChatRole.Assistant, text[(text.Length / 2)..]);
    }
}
