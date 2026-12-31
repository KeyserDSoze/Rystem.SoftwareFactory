import { expect, test } from '@playwright/test';
import { candidate, preview, receipt } from './ai-history-retention.fixture.ts';

test('Retention requires preview, selection and typed confirmation', async ({ page }) => {
  let purges = 0;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let body: unknown = [];
    if (path === '/api/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/api/ai/retention/preview') {
      expect(route.request().postDataJSON()).toEqual({ days: 90 }); body = preview;
    } else if (path === '/api/ai/retention/purge') {
      purges++; expect(route.request().postDataJSON()).toEqual({ days: 90, selections: receipt.deleted, confirmation: 'DELETE AI HISTORY' });
      body = receipt;
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Settings' }).click();
  await page.getByText('AI history retention', { exact: true }).click();
  const panel = page.locator('details.job').filter({ has: page.getByText('AI history retention', { exact: true }) });
  await panel.getByRole('button', { name: 'Preview eligible records' }).click();
  const deleteButton = panel.getByRole('button', { name: 'Delete selected records' });
  await expect(deleteButton).toBeDisabled();
  await panel.getByRole('checkbox', { name: new RegExp(candidate.id) }).check();
  await expect(deleteButton).toBeDisabled();
  await panel.getByLabel('Type DELETE AI HISTORY to confirm').fill('DELETE AI HISTORY');
  await deleteButton.click();
  await expect(panel.getByRole('status')).toContainText(receipt.id);
  expect(purges).toBe(1);
});

test('A conflict clears the stale preview without retrying deletion', async ({ page }) => {
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    if (path === '/api/ai/retention/purge') {
      await route.fulfill({ status: 409, json: { error: 'The document changed. Reload and retry.' } }); return;
    }
    const body = path === '/api/settings' ? { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 }
      : path === '/api/ai/retention/preview' ? preview : [];
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Settings' }).click();
  await page.getByText('AI history retention', { exact: true }).click();
  await page.getByRole('button', { name: 'Preview eligible records' }).click();
  await page.getByRole('checkbox', { name: new RegExp(candidate.id) }).check();
  await page.getByLabel('Type DELETE AI HISTORY to confirm').fill('DELETE AI HISTORY');
  await page.getByRole('button', { name: 'Delete selected records' }).click();
  await expect(page.getByRole('alert')).toContainText('document changed');
  await expect(page.getByRole('button', { name: 'Delete selected records' })).toHaveCount(0);
});
