import type { WorkflowRendererOptions } from '@bbq-chat/widgets';

const amounts = [
  ['itemPrice', 'Item price'],
  ['eligibleAmount', 'Eligible amount'],
  ['credit', 'Prior goodwill credit'],
  ['refund', 'Proposed refund'],
  ['approvalLimit', 'Agent approval limit']
] as const;

const money = new Intl.NumberFormat('en-GB', { style: 'currency', currency: 'GBP' });

export const damagedShipmentRenderers: WorkflowRendererOptions = {
  renderStep(step) {
    if (step.rendererKey !== 'damaged-shipment' || step.stepKey !== 'refund-review') return;
    const details = step.presentation as Record<string, unknown> | undefined;
    if (!details || typeof details['item'] !== 'string' || details['currency'] !== 'GBP') return;

    const body = document.createElement('div');
    const heading = document.createElement('h3');
    heading.textContent = 'Refund breakdown';
    const item = document.createElement('p');
    item.textContent = details['item'];
    const list = document.createElement('dl');
    for (const [key, label] of amounts) {
      const value = details[key];
      if (typeof value !== 'number' || !Number.isFinite(value)) return;
      const term = document.createElement('dt');
      const description = document.createElement('dd');
      term.textContent = label;
      description.textContent = money.format(value);
      list.append(term, description);
    }
    body.append(heading, item, list);
    return body;
  },

  renderWizard({ step }) {
    if (step.rendererKey !== 'damaged-shipment' || step.stepNumber === 0 || step.choices.length) return;

    const receipt = document.createElement('section');
    receipt.setAttribute('aria-label', step.title);
    const heading = document.createElement('h2');
    heading.textContent = 'Shipment review receipt';
    heading.tabIndex = -1;
    const outcome = document.createElement('p');
    outcome.textContent = step.content;
    receipt.append(heading, outcome);
    if (step.error) {
      const error = document.createElement('p');
      error.setAttribute('role', 'alert');
      error.textContent = step.error;
      receipt.append(error);
    }
    return receipt;
  }
};
