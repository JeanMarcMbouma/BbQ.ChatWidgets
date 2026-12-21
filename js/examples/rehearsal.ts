import { renderWorkflowWizard } from '../src/renderers/WorkflowWizard';
import preview from '../../test-fixtures/workflow-preview.json';

const host = document.querySelector<HTMLElement>('#wizard')!;
const counter = document.querySelector<HTMLElement>('#counter')!;

function render(index = 0, submitted = 0) {
  const { content, hint, choices } = preview.nodes[index];
  counter.textContent = String(submitted);
  renderWorkflowWizard(
    host,
    {
      id: 'offline',
      title: 'Damaged shipment',
      content,
      hint,
      stepNumber: submitted + 1,
      choices: choices.map(({ label, inputLabel }, i) => ({
        label,
        inputLabel,
        action: String(i),
      })),
      // Only the initial snapshot has a fixture. A server would rebase it on every step.
      preview: index === 0 ? preview : null,
    },
    (action) => render(choices[Number(action)].next, submitted + 1),
    { startInRehearsal: true }
  );
}

document.querySelector('#reset')!.addEventListener('click', () => render());
render();
