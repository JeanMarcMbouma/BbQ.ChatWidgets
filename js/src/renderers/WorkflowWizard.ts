import { attachRehearsal, rehearsalStyles } from './WorkflowRehearsal';
import type { WorkflowStepState } from '../models/WorkflowStepState';

const styles =
  rehearsalStyles +
  `
  :host { display: block; min-width: 0; }
  section { box-sizing: border-box; border: 1px solid var(--color-border-light, #a5aaa8);
    border-radius: .75rem; padding: 1rem; margin: .5rem 0; color: inherit;
    background: var(--color-bg-secondary, transparent); }
  header { display: flex; gap: .5rem 1rem; flex-wrap: wrap; align-items: baseline; }
  h2 { margin: 0; font-size: 1rem; }
  header span { font-size: .85rem; }
  p { margin: .65rem 0; white-space: pre-wrap; overflow-wrap: anywhere; }
  fieldset { min-width: 0; border: 0; padding: 0; margin: .5rem 0; }
  legend { font-weight: 600; margin-bottom: .25rem; }
  label { display: block; margin: .4rem 0; }
  input[type=text] { display: block; box-sizing: border-box; width: 100%; max-width: 32rem;
    margin-top: .35rem; padding: .5rem; font: inherit; color: inherit;
    background: var(--color-input-bg, Canvas); border: 1px solid #8a9290; border-radius: .35rem; }
  .actions { display: flex; flex-wrap: wrap; gap: .5rem; margin-top: .75rem; }
  button { font: inherit; color: inherit; background: transparent; cursor: pointer;
    border: 1px solid currentColor; border-radius: .4rem; padding: .45rem .8rem; }
  button:disabled { opacity: .6; cursor: default; }
  button[type=submit] { color: var(--color-button-text, white);
    background: var(--color-accent, #28634c); border-color: transparent; }
  [role=alert] { font-weight: 600; }
  [hidden] { display: none; }
`;

/** Context available to a full workflow renderer. */
export interface WorkflowWizardRenderContext {
  step: WorkflowStepState;
  /** Whether a choice is currently being submitted. */
  readonly busy: boolean;
  /** Submit a choice from the current snapshot. */
  submit: (action: string, answer?: string) => Promise<void>;
  /** Compose the default wizard, including any custom step body. */
  renderDefault: () => HTMLElement;
}

/** Optional author-supplied workflow layouts. Returning no node uses the default. */
export interface WorkflowRendererOptions {
  /** Open eligible steps in preview mode. Live choices still require a separate submission. */
  startInRehearsal?: boolean;
  renderStep?: (step: WorkflowStepState) => Node | null | undefined;
  renderWizard?: (context: WorkflowWizardRenderContext) => Node | null | undefined;
}

function createElement<K extends keyof HTMLElementTagNameMap>(
  document: Document,
  tag: K,
  text?: string
): HTMLElementTagNameMap[K] {
  const element = document.createElement(tag);
  if (text) element.textContent = text;
  return element;
}

/** Render the latest workflow step in a stable host element. */
export function renderWorkflowWizard(
  host: HTMLElement,
  step: WorkflowStepState,
  onAction: (action: string, payload: Record<string, string>) => void | Promise<void>,
  options: WorkflowRendererOptions = {}
): void {
  const document = host.ownerDocument;
  const root = host.shadowRoot ?? host.attachShadow({ mode: 'open' });
  const focused = !!root.activeElement;
  const feedback = createElement(document, 'p');
  feedback.setAttribute('role', 'alert');
  feedback.hidden = true;
  host.removeAttribute('aria-busy');
  let busy = false;

  function reportError(message: string) {
    feedback.textContent = message;
    feedback.hidden = false;
  }

  async function submit(action: string, answer?: string) {
    if (busy || !root.contains(feedback)) return;
    const choice = step.choices.find((item) => item.action === action);
    if (!choice) {
      reportError('Choose an option from the current step.');
      return;
    }
    if (choice.inputLabel && !answer?.trim()) {
      reportError('Enter a value to continue.');
      return;
    }

    feedback.hidden = true;
    busy = true;
    host.setAttribute('aria-busy', 'true');
    const controls = Array.from(
      root.querySelectorAll<
        HTMLInputElement | HTMLButtonElement | HTMLSelectElement | HTMLTextAreaElement
      >('button:enabled, input:enabled, select:enabled, textarea:enabled')
    );
    controls.forEach((control) => (control.disabled = true));
    try {
      await onAction(action, choice.inputLabel ? { answer: answer! } : {});
    } catch {
      reportError('The action could not be sent. Try again.');
    } finally {
      busy = false;
      controls.forEach((control) => (control.disabled = false));
      if (root.contains(feedback)) host.removeAttribute('aria-busy');
    }
  }

  function renderDefault() {
    const panel = createElement(document, 'section');
    panel.setAttribute('aria-label', step.title);
    const header = createElement(document, 'header');
    const title = createElement(document, 'h2', step.title);
    title.tabIndex = -1;
    const status = createElement(
      document,
      'span',
      step.choices.length
        ? `Step ${step.stepNumber}`
        : step.stepNumber > 0
          ? 'Complete'
          : 'Unavailable'
    );
    status.setAttribute('role', 'status');
    header.append(title, status);
    panel.append(header);
    const live = step.preview ? createElement(document, 'div') : panel;
    if (live !== panel) panel.append(live);
    live.append(options.renderStep?.(step) ?? createElement(document, 'p', step.content));
    if (step.hint) live.append(createElement(document, 'p', step.hint));
    if (step.error) {
      const error = createElement(document, 'p', step.error);
      error.setAttribute('role', 'alert');
      live.append(error);
    }
    renderChoices(live, step, submit);
    if (step.preview) attachRehearsal(panel, live, step, options.startInRehearsal);
    return panel;
  }

  const rendered =
    options.renderWizard?.({
      step,
      get busy() {
        return busy;
      },
      submit,
      renderDefault,
    }) ?? renderDefault();
  root.replaceChildren(createElement(document, 'style', styles), rendered, feedback);
  if (focused) root.querySelector<HTMLElement>('[tabindex="-1"]')?.focus();
}

function renderChoices(
  panel: HTMLElement,
  step: WorkflowStepState,
  submit: WorkflowWizardRenderContext['submit']
) {
  const create = <K extends keyof HTMLElementTagNameMap>(tag: K, text?: string) =>
    createElement(panel.ownerDocument, tag, text);
  if (step.choices.length === 0) return;
  if (step.choices.every((choice) => !choice.inputLabel)) {
    const actions = create('div');
    actions.className = 'actions';
    for (const choice of step.choices) {
      const button = create('button', choice.label);
      button.type = 'button';
      button.addEventListener('click', () => void submit(choice.action));
      actions.append(button);
    }
    panel.append(actions);
    return;
  }

  const form = create('form');
  let selected = step.choices.length === 1 ? step.choices[0] : undefined;
  const field = create('label');
  const answer = create('input');
  answer.type = 'text';
  answer.name = 'answer';
  answer.addEventListener('input', () => answer.setCustomValidity(''));
  const actions = create('div');
  actions.className = 'actions';
  const submitButton = create('button');
  submitButton.type = 'submit';
  actions.append(submitButton);

  function showSelectedChoice() {
    field.hidden = !selected?.inputLabel;
    answer.required = !!selected?.inputLabel;
    answer.value = '';
    answer.setCustomValidity('');
    field.replaceChildren(selected?.inputLabel ?? '', answer);
    submitButton.textContent = selected?.label ?? 'Continue';
    submitButton.disabled = !selected;
  }

  if (step.choices.length > 1) {
    const options = create('fieldset');
    options.append(create('legend', 'Choose an option'));
    for (const choice of step.choices) {
      const option = create('label');
      const radio = create('input');
      radio.type = 'radio';
      radio.name = 'workflow-choice';
      radio.addEventListener('change', () => {
        selected = choice;
        showSelectedChoice();
      });
      option.append(radio, ' ', choice.label);
      options.append(option);
    }
    form.append(options);
  }

  form.append(field, actions);
  showSelectedChoice();
  form.addEventListener('submit', (event) => {
    event.preventDefault();
    if (!selected) return;
    if (selected.inputLabel && !answer.value.trim()) {
      answer.setCustomValidity('Enter a value to continue.');
      answer.reportValidity();
      return;
    }
    void submit(selected.action, answer.value);
  });
  panel.append(form);
}
