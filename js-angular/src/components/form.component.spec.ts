/// <reference types="node" />
import { readFileSync } from 'node:fs';
import { TestBed } from '@angular/core/testing';
import type { FormWidget } from '@bbq-chat/widgets';
import { describe, expect, it, vi } from 'vitest';
import { FormWidgetComponent } from './form.component';

type InvoiceWidget = Pick<FormWidget, 'action' | 'title' | 'fields' | 'actions' | 'layout'>;

const invoice = () => JSON.parse(readFileSync('../test-fixtures/invoice-form-layout.json', 'utf8')) as InvoiceWidget;

async function render(widget: InvoiceWidget) {
  TestBed.configureTestingModule({ imports: [FormWidgetComponent] });
  const fixture = TestBed.createComponent(FormWidgetComponent);
  const action = vi.fn();
  fixture.componentInstance.widgetAction = action;
  fixture.componentRef.setInput('widget', widget);
  fixture.detectChanges();
  // The component mounts dynamic field widgets after view init.
  await new Promise<void>(resolve => setTimeout(resolve, 0));
  fixture.detectChanges();
  await fixture.whenStable();
  return { fixture, action, root: fixture.nativeElement as HTMLElement };
}

function fieldControl(root: HTMLElement, field: string): HTMLInputElement {
  const slot = root.querySelector(`[data-form-field="${field}"]`)!;
  return slot.parentElement!.querySelector<HTMLInputElement>('input')!;
}

describe('Angular invoice form layout', () => {
  it('renders aligned read-only details and dispatches only a grouped field without submitting', async () => {
    const widget = invoice();
    // Reverse the model order to verify that renderer slots, labels, and controls
    // are bound by field name even when the layout chooses a different order.
    const { root, fixture, action } = await render({ ...widget, fields: [...widget.fields].reverse() });
    const inline = root.querySelector('.bbq-form-group-inline')!;
    const stack = root.querySelector('.bbq-form-group-stack')!;
    const lookup = inline.querySelector<HTMLButtonElement>('.bbq-form-field-action')!;
    const invoiceField = fieldControl(root, 'invoiceNumber');
    const reference = fieldControl(root, 'reference');
    const submit = root.querySelector<HTMLButtonElement>('.bbq-form-actions .bbq-form-submit')!;

    expect(inline.contains(invoiceField)).toBe(true);
    expect(stack.contains(reference)).toBe(true);
    expect(inline.querySelector('label')?.htmlFor).toBe(invoiceField.id);
    expect(stack.querySelector('label')?.htmlFor).toBe(reference.id);
    expect(lookup.type).toBe('button');
    expect(invoiceField.maxLength).toBeGreaterThanOrEqual(2);
    const details = root.querySelector('.bbq-form-key-values')!;
    expect(Array.from(details.children, element => element.tagName)).toEqual(['DT', 'DD', 'DT', 'DD']);
    expect(Array.from(details.querySelectorAll('dd'), element => element.textContent?.trim())).toEqual(['Jean Marc', '01']);

    invoiceField.value = '01';
    expect(reference.value).toBe('');
    lookup.click();
    expect(action.mock.calls).toEqual([['invoice.lookup', { invoiceNumber: '01' }]]);
    expect(fixture.componentInstance.isSubmitted).toBe(false);
    expect(submit.disabled).toBe(false);

    reference.value = 'R-007';
    submit.click();
    expect(action.mock.calls).toEqual([
      ['invoice.lookup', { invoiceNumber: '01' }],
      [widget.action, { invoiceNumber: '01', reference: 'R-007' }],
    ]);
    expect(fixture.componentInstance.isSubmitted).toBe(true);
    expect(lookup.disabled).toBe(true);
  });

  it('keeps the existing footer and required-field validation for forms without a layout', async () => {
    const widget = invoice();
    const { root, action } = await render({ ...widget, layout: undefined });
    const invoiceField = fieldControl(root, 'invoiceNumber');
    const reference = fieldControl(root, 'reference');
    const submit = root.querySelector<HTMLButtonElement>('.bbq-form-submit')!;
    expect(root.querySelector('.bbq-form-layout, .bbq-form-field-action, .bbq-form-key-values')).toBeNull();

    submit.click();
    expect(action).not.toHaveBeenCalled();
    invoiceField.value = '01';
    reference.value = 'R-007';
    submit.click();
    expect(action).toHaveBeenCalledExactlyOnceWith(widget.action, { invoiceNumber: '01', reference: 'R-007' });
  });
});
