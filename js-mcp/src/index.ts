import { renderWorkflowWizard, type WorkflowStepState } from '@bbq-chat/widgets';
import { z } from 'zod';

const choice = z.object({
  action: z.string().min(1),
  label: z.string(),
  inputLabel: z.string().nullish(),
  requiresApproval: z.boolean().optional(),
});
const route = z.object({
  destination: z.int().nonnegative(),
  pathCount: z.string(),
  shortest: z.array(z.int().nonnegative()),
  fewestInputs: z.array(z.int().nonnegative()),
});
const preview = z
  .object({
    nodes: z
      .array(
        z.object({
          content: z.string(),
          hint: z.string().nullish(),
          choices: z
            .array(
              z.object({
                label: z.string(),
                inputLabel: z.string().nullish(),
                next: z.int().nonnegative(),
              })
            )
            .max(8),
        })
      )
      .min(1)
      .max(32),
    outcomes: z.array(route).max(32),
  })
  .refine(
    ({ nodes, outcomes }) =>
      nodes.every((node, i) => node.choices.every((c) => c.next > i && c.next < nodes.length)) &&
      outcomes.every((o) => o.destination < nodes.length)
  );

/** Only data that the view understands crosses the host boundary. */
export const interactionSchema = z
  .object({
    schemaVersion: z.literal('1.0'),
    id: z.string().min(1),
    revision: z.int().positive(),
    status: z.string(),
    receipt: z.string().nullish(),
    step: z.object({
      id: z.string(),
      title: z.string(),
      content: z.string(),
      stepNumber: z.int().nonnegative(),
      hint: z.string().nullish(),
      error: z.string().nullish(),
      choices: z.array(choice).max(8),
      preview: preview.nullish(),
    }),
  })
  .refine((value) => value.id === value.step.id);
export type Interaction = z.infer<typeof interactionSchema>;

const passive = z.discriminatedUnion('type', [
  z.object({
    type: z.literal('card'),
    action: z.literal('display'),
    label: z.string(),
    title: z.string(),
    description: z.string().nullish(),
    imageUrl: z.null().optional(),
  }),
  z.object({
    type: z.literal('progressbar'),
    action: z.literal('display'),
    label: z.string(),
    value: z.int().nonnegative(),
    max: z.int().positive(),
  }),
]);

export interface ToolResult {
  structuredContent?: unknown;
  isError?: boolean;
  content?: { type: string; text?: string }[];
}

export type Invoke = (name: string, args: Record<string, unknown>) => Promise<ToolResult>;

function text(result: ToolResult) {
  return (
    result.content?.find((item) => item.type === 'text')?.text || 'Unable to display this result.'
  );
}

/** Mount once per app instance. Omit the callback for read-only hosts. */
export function createInteractionView(container: HTMLElement, invoke?: Invoke) {
  const doc = container.ownerDocument;
  const title = doc.createElement('div');
  const panel = doc.createElement('div');
  const message = doc.createElement('p');
  const refresh = doc.createElement('button');
  refresh.type = 'button';
  refresh.textContent = 'Refresh status';
  refresh.hidden = true;
  message.setAttribute('role', 'status');
  container.replaceChildren(title, panel, message, refresh);
  let current: Interaction | undefined;
  let pending: { key: string; requestId: string } | undefined;

  async function update(name: string, args: Record<string, unknown>) {
    const snapshot = current;
    if (!invoke || !snapshot) return;
    refresh.disabled = true;
    try {
      const next = await invoke(name, args);
      if (current !== snapshot) return;
      if (next.isError) {
        message.textContent = text(next);
        return;
      }
      const parsed = interactionSchema.parse(next.structuredContent);
      if (snapshot.id !== parsed.id) throw new Error('Interaction changed');
      show(next);
    } catch {
      if (current === snapshot)
        message.textContent = 'No verified response. Refresh status before retrying.';
    } finally {
      refresh.disabled = false;
    }
  }
  refresh.addEventListener('click', () => {
    if (current) void update('inspect_workflow', { id: current.id });
  });

  function show(result: ToolResult) {
    const parsed = interactionSchema.safeParse(result.structuredContent);
    if (parsed.success && current?.id === parsed.data.id && parsed.data.revision < current.revision)
      return;
    if (
      !parsed.success ||
      parsed.data.id !== current?.id ||
      parsed.data.revision !== current.revision
    )
      pending = undefined;
    current = undefined;
    title.replaceChildren();
    panel.replaceChildren();
    message.textContent = '';
    refresh.hidden = true;
    if (result.isError || !parsed.success) {
      if (result.isError) {
        message.textContent = text(result);
        return;
      }
      const display = passive.safeParse((result.structuredContent as { widget?: unknown })?.widget);
      if (!display.success) {
        message.textContent = text(result);
        return;
      }
      const widget = display.data;
      const heading = doc.createElement('strong');
      heading.textContent = widget.label;
      title.append(heading);
      if (widget.type === 'progressbar' && widget.value <= widget.max) {
        const bar = doc.createElement('progress');
        bar.max = widget.max;
        bar.value = widget.value;
        bar.setAttribute('aria-label', widget.label);
        panel.append(bar, ' ' + widget.value + '/' + widget.max);
      } else if (widget.type === 'card') {
        const h = doc.createElement('h2');
        h.textContent = widget.title;
        panel.append(h, widget.description ?? '');
      } else message.textContent = text(result);
      return;
    }

    const snapshot = (current = parsed.data);
    const { id, revision, step, receipt } = snapshot;
    title.textContent = 'Review ' + id + ' · Revision ' + revision;
    refresh.hidden = !invoke || !step.choices.length;
    const ordinary = step.choices.filter((c) => !c.requiresApproval);
    const gated = ordinary.length !== step.choices.length;
    if (receipt) message.textContent = 'Receipt ' + receipt;
    else if (gated)
      message.textContent = 'Human approval required. Open this ID in the authorised reviewer.';
    else if (!invoke && step.choices.length)
      message.textContent = 'Read-only host. Continue with the workflow tools.';

    if (step.choices.length && (!invoke || !ordinary.length)) {
      const heading = doc.createElement('h2');
      heading.textContent = step.title;
      panel.append(heading, step.content);
      for (const c of step.choices) {
        const line = doc.createElement('p');
        line.textContent = c.label + (c.inputLabel ? ' — ' + c.inputLabel : '');
        panel.append(line);
      }
      return;
    }
    const wizard = doc.createElement('div');
    panel.append(wizard);
    const live: WorkflowStepState = { ...step, choices: ordinary };
    renderWorkflowWizard(
      wizard,
      live,
      async (action, payload) => {
        if (snapshot !== current || !ordinary.some((c) => c.action === action)) return;
        const key = JSON.stringify([id, revision, action, payload.answer]);
        if (pending?.key !== key) pending = { key, requestId: crypto.randomUUID() };
        await update('resume_workflow', {
          id,
          revision,
          action,
          ...payload,
          requestId: pending.requestId,
        });
      },
      {
        // Sandboxes may disallow native form submission, even with preventDefault.
        renderWizard({ renderDefault }) {
          const view = renderDefault();
          const form = view.querySelector('form');
          const button = form?.querySelector<HTMLButtonElement>('button[type=submit]');
          if (button && form) {
            button.type = 'button';
            const send = () => {
              if (!button.disabled && form.reportValidity()) {
                form.dispatchEvent(new Event('submit', { cancelable: true }));
              }
            };
            button.addEventListener('click', send);
            form.addEventListener('keydown', (e) => {
              if (e.key === 'Enter' && !e.isComposing && e.target instanceof HTMLInputElement) {
                e.preventDefault();
                send();
              }
            });
          }
          return view;
        },
      }
    );
  }
  return { show };
}
