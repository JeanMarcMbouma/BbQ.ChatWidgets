using BbQ.ChatWidgets.Blazor.Components;
using BbQ.ChatWidgets.Workflows;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BbQ.ChatWidgets.Tests.Renderers;

public sealed class WorkflowWizardTests
{
    [Fact]
    public async Task CustomStepCanBeComposedInsideAFullWizardRenderer()
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var rendered = await renderer.RenderComponentAsync<WorkflowWizard>(Parameters(
                stepRenderer: _ => builder => builder.AddContent(0, "Structured refund breakdown"),
                wizardRenderer: context => builder =>
                {
                    builder.OpenElement(0, "article");
                    builder.AddContent(1, context.RenderDefault);
                    builder.CloseElement();
                }));
            var html = rendered.ToHtmlString();
            Assert.Contains("<article>", html);
            Assert.Contains("Structured refund breakdown", html);
            Assert.DoesNotContain("Plain refund summary", html);
            Assert.Contains("Confirm", html);
        });
    }

    [Fact]
    public async Task FullWizardCanSubmitCurrentChoicesAndRejectsMissingInput()
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var submissions = new List<(string Action, object? Payload)>();
            WorkflowWizardRenderContext? context = null;
            var callback = EventCallback.Factory.Create<(string Action, object? Payload)>(
                this, (Action<(string Action, object? Payload)>)submissions.Add);
            var rendered = await renderer.RenderComponentAsync<WorkflowWizard>(Parameters(
                wizardRenderer: current =>
                {
                    context = current;
                    return builder => builder.AddContent(0, "Full custom layout");
                },
                onAction: callback));
            Assert.Contains("Full custom layout", rendered.ToHtmlString());
            Assert.DoesNotContain("Plain refund summary", rendered.ToHtmlString());
            Assert.NotNull(context);
            await context.SubmitAsync("stale");
            await context.SubmitAsync("confirm", " ");
            Assert.Empty(submissions);
            Assert.Contains("Enter a value", rendered.ToHtmlString());
            await context.SubmitAsync("confirm", "Review the shipping label.");
            var item = Assert.Single(submissions);
            Assert.Equal("confirm", item.Action);
            Assert.Equal("Review the shipping label.", Assert.IsType<Dictionary<string, object?>>(item.Payload)["answer"]);
        });
    }

    private static ParameterView Parameters(
        Func<WorkflowStepState, RenderFragment?>? stepRenderer = null,
        Func<WorkflowWizardRenderContext, RenderFragment?>? wizardRenderer = null,
        EventCallback<(string Action, object? Payload)> onAction = default) =>
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(WorkflowWizard.Step)] = new WorkflowStepState("test", "Shipment review", 2,
                "Plain refund summary", null, [new("confirm", "Confirm", "Reason")]),
            [nameof(WorkflowWizard.StepRenderer)] = stepRenderer,
            [nameof(WorkflowWizard.WizardRenderer)] = wizardRenderer,
            [nameof(WorkflowWizard.OnAction)] = onAction
        });
}
