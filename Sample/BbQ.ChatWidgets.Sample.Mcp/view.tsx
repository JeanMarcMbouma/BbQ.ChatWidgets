import { useState } from 'react';
import { createRoot } from 'react-dom/client';
import { useApp } from '@modelcontextprotocol/ext-apps/react';
import type { WorkflowRendererOptions, WorkflowStepState } from '@bbq-chat/widgets';
import { WorkflowWizard } from '../BbQ.ChatWidgets.Sample.React/ClientApp/src/components/WorkflowWizard';

type Review = { revision: number; step: WorkflowStepState };

// Some MCP hosts use a sandbox without allow-forms. Keep the wizard, but
// invoke its choice callback without attempting native form submission.
const sandboxWizard: WorkflowRendererOptions = {
  renderWizard({ step, renderDefault, submit }) {
    const panel = renderDefault();
    const choice = step.choices.length === 1 ? step.choices[0] : undefined;
    const field = panel.querySelector<HTMLInputElement>('input[name="answer"]');
    const button = panel.querySelector<HTMLButtonElement>('button[type="submit"]');
    if (choice?.inputLabel && field && button) {
      button.type = 'button';
      const confirm = () => { if (!button.disabled) void submit(choice.action, field.value); };
      button.addEventListener('click', confirm);
      field.addEventListener('keydown', (event) => {
        if (event.key === 'Enter' && !event.isComposing) {
          event.preventDefault();
          confirm();
        }
      });
    }
    return panel;
  },
};

function RefundView() {
  const [review, setReview] = useState<Review | null>(null);
  const { app, error } = useApp({
    appInfo: { name: 'ChatWidgets refund approval', version: '1.0.0' },
    capabilities: {},
    onAppCreated(app) {
      app.ontoolresult = (result) => {
        if (!result.isError && result.structuredContent?.step) {
          setReview(result.structuredContent as Review);
        }
      };
    },
  });

  if (error) return <p role="alert">Could not connect to the MCP host.</p>;
  if (!app || !review) return <p role="status">Waiting for the simulated refund…</p>;
  const currentReview = review;
  const connectedApp = app;
  async function onAction(action: string, payload: Record<string, string>) {
    const result = await connectedApp.callServerTool({
      name: 'refund_demo_decide',
      arguments: { reviewId: currentReview.step.id, revision: currentReview.revision, action, answer: payload.answer },
    });
    if (result.isError || !result.structuredContent?.step) throw new Error('Decision not accepted');
    const next = result.structuredContent as Review;
    setReview((current) => current?.step.id === next.step.id && next.revision >= current.revision ? next : current);
  }

  return <main aria-label="Simulated refund approval">
    <p>Simulation only. No money moves.</p>
    <WorkflowWizard step={review.step} onAction={onAction} rendererOptions={sandboxWizard} />
  </main>;
}

createRoot(document.getElementById('root')!).render(<RefundView />);
