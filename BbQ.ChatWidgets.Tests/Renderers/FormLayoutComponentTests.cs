using System.Text.Json;
using BbQ.ChatWidgets.Blazor.Components;
using BbQ.ChatWidgets.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BbQ.ChatWidgets.Tests.Renderers;

public sealed class FormLayoutComponentTests
{
    [Fact]
    public async Task InvoiceFixtureRendersInlineLookupAlignedSummaryAndStackedReference()
    {
        var form = ReadInvoiceFixture();
        var html = await RenderAsync(form);

        Assert.Contains("bbq-form-group-inline bbq-form-group-primary", html);
        Assert.Contains("bbq-form-group-stack", html);
        var inline = html.IndexOf("bbq-form-group-inline", StringComparison.Ordinal);
        var inlineInput = html.IndexOf(">Invoice number</label>", inline, StringComparison.Ordinal);
        var lookup = html.IndexOf("<button type=\"button\" class=\"bbq-button bbq-form-field-action\"", inline, StringComparison.Ordinal);
        var summary = html.IndexOf("<dl ", inline, StringComparison.Ordinal);
        var reference = html.IndexOf("bbq-form-group-stack", inline, StringComparison.Ordinal);
        var footer = html.IndexOf("bbq-form-actions", inline, StringComparison.Ordinal);
        Assert.True(inline < inlineInput && inlineInput < lookup && lookup < summary && summary < reference && reference < footer);
        Assert.Contains("Look up", html);
        Assert.Matches("<dt(?: [^>]*)?>Name</dt>", html);
        Assert.Matches("<dd(?: [^>]*)?>Jean Marc</dd>", html);
        Assert.Matches("<dt(?: [^>]*)?>Invoice No</dt>", html);
        Assert.Matches("<dd(?: [^>]*)?>01</dd>", html);
        Assert.Contains("bbq-form-action-submit", html);
        Assert.Contains("bbq-form-action-cancel", html);
    }

    [Fact]
    public async Task LegacyFormKeepsItsExistingFieldStructureAndFooter()
    {
        var html = await RenderAsync(ReadInvoiceFixture() with { Layout = null });

        Assert.Contains("Invoice number", html);
        Assert.Contains("bbq-form-action-submit", html);
        Assert.DoesNotContain("bbq-form-layout", html);
        Assert.DoesNotContain("bbq-form-field-action", html);
        Assert.DoesNotContain("bbq-form-key-values", html);
    }

    // Dispatch the events actually wired to native rendered controls.
#pragma warning disable BL0006
    [Fact]
    public async Task LookupDoesNotSubmitOrLeakOtherFieldValues()
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new InteractionRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var calls = new List<(string Action, object? Payload)>();

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.MountAsync(ReadInvoiceFixture(),
                EventCallback.Factory.Create<(string Action, object? Payload)>(this, calls.Add));

            var invoiceInput = renderer.Handlers(root, "input", "onchange").First();
            await renderer.DispatchEventAsync(invoiceInput, null, new ChangeEventArgs { Value = "01" });
            await LookupAsync(); // Reference is still empty and required.

            var referenceInput = renderer.Handlers(root, "input", "onchange").Last();
            await renderer.DispatchEventAsync(referenceInput, null, new ChangeEventArgs { Value = "internal reference" });
            await LookupAsync(); // Reference is present but still not sent by Lookup.

            var submit = renderer.Handlers(root, "button", "onclick", "bbq-form-action-submit").Single();
            await renderer.DispatchEventAsync(submit, null, new MouseEventArgs());
            Assert.Equal(3, calls.Count);
            foreach (var call in calls.Take(2))
            {
                Assert.Equal("invoice.lookup", call.Action);
                var payload = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(call.Payload);
                Assert.Equal("invoiceNumber", Assert.Single(payload).Key);
                Assert.Equal("01", payload["invoiceNumber"]);
            }

            Assert.Equal("invoice.submit", calls[2].Action);
            var submitted = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(calls[2].Payload);
            Assert.Equal("01", submitted["invoiceNumber"]);
            Assert.Equal("internal reference", submitted["reference"]);

            Task LookupAsync() => renderer.DispatchEventAsync(
                renderer.Handlers(root, "button", "onclick", "bbq-form-field-action").Single(),
                null, new MouseEventArgs());
        });
    }

    private static FormWidget ReadInvoiceFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "test-fixtures", "invoice-form-layout.json");
        return Assert.IsType<FormWidget>(JsonSerializer.Deserialize<ChatWidget>(File.ReadAllText(path), Serialization.Default));
    }

    private static async Task<string> RenderAsync(FormWidget form)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var view = await renderer.RenderComponentAsync<FormWidgetComponent>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { [nameof(FormWidgetComponent.Widget)] = form }));
            return view.ToHtmlString();
        });
    }

    // Exercise the native Blazor event pipeline without adding a browser or test dependency.
    private sealed class InteractionRenderer(IServiceProvider services, ILoggerFactory loggerFactory)
        : Renderer(services, loggerFactory)
    {
        public override Dispatcher Dispatcher { get; } = Microsoft.AspNetCore.Components.Dispatcher.CreateDefault();
        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
        protected override void HandleException(Exception exception) =>
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();

        public async Task<int> MountAsync(FormWidget form, EventCallback<(string Action, object? Payload)> callback)
        {
            var id = AssignRootComponentId(InstantiateComponent(typeof(FormWidgetComponent)));
            await RenderRootComponentAsync(id, ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(FormWidgetComponent.Widget)] = form,
                [nameof(FormWidgetComponent.OnAction)] = callback
            }));
            return id;
        }

        public IEnumerable<ulong> Handlers(int componentId, string element, string attribute, string? className = null)
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            for (var i = 0; i < frames.Count; i++)
            {
                var frame = frames.Array[i];
                if (frame.FrameType == RenderTreeFrameType.Component)
                {
                    foreach (var handler in Handlers(frame.ComponentId, element, attribute, className))
                        yield return handler;
                }
                else if (frame.FrameType == RenderTreeFrameType.Element && frame.ElementName == element)
                {
                    ulong handler = 0;
                    var matchedClass = className is null;
                    for (var j = i + 1; j < i + frame.ElementSubtreeLength &&
                        frames.Array[j].FrameType == RenderTreeFrameType.Attribute; j++)
                    {
                        var candidate = frames.Array[j];
                        if (candidate.AttributeName == attribute)
                            handler = candidate.AttributeEventHandlerId;
                        else if (candidate.AttributeName == "class" && className is not null &&
                            candidate.AttributeValue is string classes)
                            matchedClass = classes.Split(' ').Contains(className, StringComparer.Ordinal);
                    }
                    if (handler != 0 && matchedClass)
                        yield return handler;
                }
            }
        }
    }
#pragma warning restore BL0006
}
