/** @vitest-environment jsdom */
import { expect, test, vi } from 'vitest';
import { renderWorkflowWizard, type WorkflowWizardRenderContext } from './WorkflowWizard';

test('two choices with different required fields share one form and submit only the chosen answer', async () => {
  const host = document.createElement('div');
  document.body.append(host);
  const onAction = vi.fn();
  renderWorkflowWizard(
    host,
    {
      id: 'test',
      title: 'Review refund',
      stepNumber: 2,
      content: 'Choose how to proceed.',
      choices: [
        { action: 'confirm', label: 'Confirm refund', inputLabel: 'Cancellation reason' },
        { action: 'defer', label: 'Send for review', inputLabel: 'Review reason' },
      ],
    },
    onAction
  );

  const root = host.shadowRoot!;
  expect(root.querySelectorAll('form')).toHaveLength(1);
  expect(root.querySelectorAll('input[type=radio]')).toHaveLength(2);
  const options = root.querySelectorAll<HTMLInputElement>('input[type=radio]');
  options[0].click();
  const input = root.querySelector<HTMLInputElement>('input[name=answer]')!;
  expect(input.parentElement?.textContent).toBe('Cancellation reason');
  input.value = 'Discard this';
  options[1].click();
  expect(input.parentElement?.textContent).toBe('Review reason');
  expect(input.value).toBe('');
  input.value = 'Check eligibility';
  root.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
  expect(onAction).toHaveBeenCalledExactlyOnceWith('defer', { answer: 'Check eligibility' });
  host.remove();
});

test('a full renderer can compose the default wizard and its custom step body', () => {
  const host = document.createElement('div');
  const step = {
    id: 'test',
    title: 'Shipment review',
    rendererKey: 'damaged-shipment',
    stepKey: 'refund-review',
    stepNumber: 3,
    content: 'Plain refund summary',
    choices: [{ action: 'confirm', label: 'Confirm' }],
  };
  const renderStep = vi.fn(() => document.createTextNode('Custom refund breakdown'));
  renderWorkflowWizard(host, step, vi.fn(), {
    renderStep,
    renderWizard: (context) => {
      const layout = document.createElement('article');
      layout.append(context.renderDefault());
      return layout;
    },
  });
  const root = host.shadowRoot!;
  expect(renderStep).toHaveBeenCalledWith(step);
  expect(root.querySelector('article section')?.textContent).toContain('Custom refund breakdown');
  expect(root.querySelector('button')?.textContent).toBe('Confirm');
  expect(root.querySelector('article section')?.textContent).not.toContain('Plain refund summary');

  renderWorkflowWizard(host, step, vi.fn(), {
    renderStep: () => null,
    renderWizard: () => null,
  });
  expect(root.querySelector('section')?.textContent).toContain('Plain refund summary');
});

test('a full renderer has a guarded submit callback and can replace all standard markup', async () => {
  const host = document.createElement('div');
  const step = {
    id: 'test',
    title: 'Shipment review',
    stepNumber: 3,
    content: 'Plain refund summary',
    choices: [{ action: 'confirm', label: 'Confirm', inputLabel: 'Reason' }],
  };
  let finish!: () => void;
  const onAction = vi.fn(() => new Promise<void>((resolve) => (finish = resolve)));
  const fullRenderer = vi.fn((context: WorkflowWizardRenderContext) => {
    const layout = document.createElement('article');
    layout.textContent = context.step.title;
    return layout;
  });
  renderWorkflowWizard(host, step, onAction, { renderWizard: fullRenderer });
  const root = host.shadowRoot!;
  const context = fullRenderer.mock.calls[0][0];
  expect(root.querySelector('section')).toBeNull();
  expect(root.querySelector('article')?.textContent).toBe('Shipment review');
  await context.submit('stale');
  expect(root.querySelector('[role=alert]')?.textContent).toBe(
    'Choose an option from the current step.'
  );
  await context.submit('confirm', '  ');
  expect(onAction).not.toHaveBeenCalled();

  const pending = context.submit('confirm', 'Check delivery');
  expect(context.busy).toBe(true);
  await context.submit('confirm', 'Duplicate');
  expect(onAction).toHaveBeenCalledExactlyOnceWith('confirm', { answer: 'Check delivery' });
  finish();
  await pending;
  expect(context.busy).toBe(false);
  renderWorkflowWizard(host, { ...step, choices: [] }, onAction);
  await context.submit('confirm', 'Old callback');
  expect(onAction).toHaveBeenCalledTimes(1);
});
