using BbQ.ChatWidgets.Workflows;
using Microsoft.AspNetCore.Components;

namespace BbQ.ChatWidgets.Blazor.Components;

/// <summary>Host-owned state and controls for replacing or composing the default wizard.</summary>
public sealed class WorkflowWizardRenderContext
{
    private readonly Func<string, string?, Task> submit;

    internal WorkflowWizardRenderContext(WorkflowStepState step, bool busy,
        RenderFragment renderDefault, Func<string, string?, Task> submit)
    {
        Step = step;
        Busy = busy;
        RenderDefault = renderDefault;
        this.submit = submit;
    }

    /// <summary>The current server snapshot, including choices and any server validation error.</summary>
    public WorkflowStepState Step { get; }

    /// <summary>Whether a choice submission is in progress.</summary>
    public bool Busy { get; }

    /// <summary>The standard wizard, including any custom step body.</summary>
    public RenderFragment RenderDefault { get; }

    /// <summary>Submits an action from this snapshot, with its required answer when applicable.</summary>
    public Task SubmitAsync(string action, string? answer = null) => submit(action, answer);
}
