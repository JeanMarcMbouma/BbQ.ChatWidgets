import { expect, test } from '@playwright/test';

test('refund wizard replaces each step in place and shares one confirmation form', async ({ page }) => {
  const threadId = 'refund-thread';
  const id = 'bbq.workflow/demo';
  const review = `${id}/0/0`;
  const confirm = `${id}/1/0`;
  const defer = `${id}/1/1`;
  const title = 'Refund review';
  const requests: string[] = [];
  await page.route('**/api/chat/message', async route => {
    const request = route.request().postDataJSON();
    expect(request.message).toContain('DEMO-1042');
    expect(request.requireWidgets).toBe(true);
    await route.fulfill({ json: {
      threadId, content: 'The order is ready to review.', widgets: [],
      workflows: [{ id, title, stepNumber: 1, content: 'Keep the order or review the refund.',
        choices: [{ action: review, label: 'Review refund' }] }]
    } });
  });
  await page.route('**/api/chat/action', async route => {
    const request = route.request().postDataJSON();
    expect(request.threadId).toBe(threadId);
    requests.push(request.action);
    if (request.action === review) {
      await route.fulfill({ json: {
        threadId, content: 'Review the £48 refund.', widgets: [],
        workflows: [{ id, title, stepNumber: 2, content: 'Review the £48 refund.', choices: [
          { action: confirm, label: 'Confirm demo cancellation', inputLabel: 'Cancellation reason' },
          { action: defer, label: 'Send for review', inputLabel: 'Review reason' }
        ] }]
      } });
    } else {
      expect(request).toMatchObject({ action: confirm, payload: { answer: 'Ordered by mistake' } });
      await route.fulfill({ json: {
        threadId, content: 'Demo cancellation and refund reviewed.', widgets: [],
        workflows: [{ id, title, stepNumber: 3, content: 'Demo cancellation and refund reviewed.', choices: [] }]
      } });
    }
  });

  await page.goto('/');
  await page.getByRole('button', { name: /^Basic Chat/ }).click();
  await page.getByRole('button', { name: 'Order cancellation and refund review' }).click();

  const wizard = page.getByRole('region', { name: title });
  await wizard.getByRole('button', { name: 'Review refund' }).click();
  await expect(wizard.getByRole('status')).toHaveText('Step 2');
  await expect(wizard.locator('form')).toHaveCount(1);
  await expect(wizard.getByRole('textbox')).toHaveCount(0);
  await wizard.getByRole('radio', { name: 'Send for review' }).check();
  await expect(wizard.getByRole('textbox', { name: 'Review reason' })).toBeVisible();
  await wizard.getByRole('radio', { name: 'Confirm demo cancellation' }).check();
  await expect(wizard.getByRole('textbox')).toHaveCount(1);
  await wizard.getByRole('textbox', { name: 'Cancellation reason' }).fill('Ordered by mistake');
  await wizard.getByRole('button', { name: 'Confirm demo cancellation' }).click();
  await expect(wizard.getByRole('status')).toHaveText('Complete');
  await expect(wizard).toContainText('Demo cancellation and refund reviewed.');
  await expect(wizard.locator('form')).toHaveCount(0);
  await expect(page.locator('.messages-list .message')).toHaveCount(2);
  expect(requests).toEqual([review, confirm]);
});
