import { expect, test } from '@playwright/test';

test('damaged-shipment overrides use a custom step and then a full receipt', async ({ page }) => {
  const id = 'sample.damage/demo';
  const action = `${id}/1/confirm`;
  const title = 'Damaged shipment review';
  await page.route('**/api/chat/action', async route => {
    const request = route.request().postDataJSON();
    expect(request.action).toBe('review_damaged_shipment');
    if (request.threadId === null) {
      expect(request.payload).toEqual({});
      await route.fulfill({ json: {
        threadId: 'demo-thread',
        content: '',
        widgets: [],
        workflows: [{
          id, title, rendererKey: 'damaged-shipment', stepKey: 'refund-review', stepNumber: 3,
          content: 'Plain shipment summary',
          hint: 'Confirming sends this case to a supervisor for approval.',
          choices: [{ action, label: 'Confirm' }],
          presentation: { item: 'Desk lamp', itemPrice: 72, eligibleAmount: 72, credit: 10, refund: 62, approvalLimit: 50, currency: 'GBP' }
        }]
      } });
      return;
    }

    expect(request).toMatchObject({ payload: { choice: action }, threadId: 'demo-thread' });
    await route.fulfill({ json: {
      threadId: 'demo-thread',
      content: '',
      widgets: [],
      workflows: [{
        id, title, rendererKey: 'damaged-shipment', stepNumber: 4,
        content: 'Demo refund of £62.00 sent to supervisor review.', choices: []
      }]
    } });
  });

  await page.goto('/');
  await page.getByRole('button', { name: /^Basic Chat/ }).click();
  await page.getByRole('button', { name: title }).click();
  const wizard = page.getByRole('region', { name: title });
  await expect(wizard.getByRole('heading', { name: 'Refund breakdown' })).toBeVisible();
  await expect(wizard.getByRole('status')).toHaveText('Step 3');
  await expect(wizard.getByText('£62.00', { exact: true })).toBeVisible();
  await expect(wizard.getByText('Plain shipment summary')).toHaveCount(0);
  await wizard.getByRole('button', { name: 'Confirm' }).click();
  await expect(wizard.getByRole('heading', { name: 'Shipment review receipt' })).toBeVisible();
  await expect(wizard.getByText('Demo refund of £62.00 sent to supervisor review.')).toBeVisible();
  await expect(wizard.getByRole('status')).toHaveCount(0);
  await expect(page.locator('.messages-list .message')).toHaveCount(0);
});
