import { afterEach, expect, test, vi } from 'vitest';
import fixture from '../../../test-fixtures/workflow-preview.json';
import { traceWorkflowRoute, type WorkflowStepState } from '../models/WorkflowStepState';
import { renderWorkflowWizard } from './WorkflowWizard';

afterEach(() => document.body.replaceChildren());

function sample(): WorkflowStepState {
  const preview = structuredClone(fixture);
  const root = preview.nodes[0];
  return {
    id: 'review',
    stepNumber: 1,
    title: 'Review',
    content: root.content,
    hint: root.hint,
    choices: root.choices.map(({ label, inputLabel }, i) => ({
      label,
      inputLabel,
      action: 'action-' + i,
    })),
    preview,
  };
}

function mount(step = sample()) {
  const host = document.createElement('div');
  document.body.append(host);
  const send = vi.fn();
  renderWorkflowWizard(host, step, send);
  const root = host.shadowRoot!;
  function click(label: string) {
    const button = [...root.querySelectorAll('button')].find(
      (el) => !el.closest('[hidden]') && el.textContent?.startsWith(label)
    );
    expect(button, label).toBeDefined();
    button!.click();
  }
  return { host, root, click, send };
}

test('both suggested paths reach the same replacement with different input requirements', () => {
  const outcome = fixture.outcomes[2];
  const fast = traceWorkflowRoute(fixture, outcome.shortest);
  const light = traceWorkflowRoute(fixture, outcome.fewestInputs);
  expect(fast.current).toEqual(light.current);
  expect(fast.inputs).toBe(1);
  expect(light.inputs).toBe(0);
  expect(() => traceWorkflowRoute(fixture, [1, -1])).toThrow(RangeError);
  expect(() => traceWorkflowRoute(fixture, [0, 0])).toThrow(RangeError);
});

test('rehearsal preserves live input, collects no answers and never submits a preview path', () => {
  const { root, click, send } = mount();
  root.querySelector<HTMLInputElement>('input[type=radio]')!.click();
  const answer = root.querySelector<HTMLInputElement>('input[name=answer]')!;
  answer.value = 'Private draft';
  click('Rehearse');
  click('Replace now');
  click('Pin and compare');
  click('Fewest inputs');
  const preview = root.querySelector('.rehearsal')!;
  expect(preview.querySelectorAll('article')).toHaveLength(2);
  expect(preview.textContent).toContain('Both routes reach the same outcome');
  expect(preview.textContent).toContain('0 required answers');
  expect(preview.textContent).toContain('2 more choices · 1 fewer required answer');
  expect(preview.textContent).not.toContain('Private draft');
  expect(preview.querySelector('input,form')).toBeNull();
  click('Back one');
  expect(preview.textContent).toContain('Confirm the replacement?');
  click('Start over');
  click('Request refund');
  expect(preview.textContent).toContain('different outcomes');
  click('Unpin');
  click('Return to live');
  expect(send).not.toHaveBeenCalled();
  expect(answer.value).toBe('Private draft');
  root
    .querySelector<HTMLFormElement>('form')!
    .dispatchEvent(new Event('submit', { cancelable: true }));
  expect(send).toHaveBeenCalledExactlyOnceWith('action-0', { answer: 'Private draft' });
});

test('preview text is inert and the next snapshot drops all local progress', () => {
  const step = sample();
  step.preview!.nodes[5].content = '<img src=x onerror=alert(1)>';
  const { root, host, click, send } = mount(step);
  click('Rehearse');
  click('Replace now');
  expect(root.querySelector('img')).toBeNull();
  expect(root.querySelector('article')!.textContent).toContain('<img');
  click('Pin and compare');
  renderWorkflowWizard(host, sample(), send);
  expect(root.querySelector('.rehearsal')!.textContent).toBe('');
  expect(root.querySelector('.preview-toggle')!.getAttribute('aria-expanded')).toBe('false');
  expect(send).not.toHaveBeenCalled();
});

test('invalid path, cycle, and stale root all leave live controls available', () => {
  for (const edit of [
    (s: WorkflowStepState) => (s.preview!.outcomes[0].shortest = [1, 1]),
    (s: WorkflowStepState) => (s.preview!.nodes[1].choices[0].next = 0),
    (s: WorkflowStepState) => (s.choices[0].label = 'New choice'),
  ]) {
    const step = sample();
    edit(step);
    const { root } = mount(step);
    expect(root.querySelector('.preview-toggle')).toBeNull();
    expect(root.querySelectorAll('input[type=radio]')).toHaveLength(3);
  }
});

test('startInRehearsal opens a valid preview but keeps server validation errors visible', () => {
  const host = document.createElement('div');
  const step = sample();
  const options = { startInRehearsal: true };
  renderWorkflowWizard(host, step, vi.fn(), options);
  expect(host.shadowRoot!.querySelector('.rehearsal')!.hasAttribute('hidden')).toBe(false);
  renderWorkflowWizard(host, { ...step, error: 'Try again' }, vi.fn(), options);
  expect(host.shadowRoot!.querySelector('.rehearsal')!.hasAttribute('hidden')).toBe(true);
  expect(host.shadowRoot!.querySelector('[role=alert]')!.closest('[hidden]')).toBeNull();
});
