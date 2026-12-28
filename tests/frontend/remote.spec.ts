import { expect, test } from '@playwright/test';

test('registers a worker and revokes its one-time credential', async ({ page }) => {
  let enabled = false;
  let registered = false;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    const worker = { id: 'worker-id', name: 'Build PC', capabilities: ['dotnet', 'react'], enabled, createdAt: '2026-01-01' };
    if (path === '/api/workers' && route.request().method() === 'POST') {
      expect(route.request().postDataJSON().capabilities).toEqual(['dotnet', 'react']);
      enabled = true; registered = true;
      await route.fulfill({ json: { worker, token: 'sfw_test_once' } });
    } else if (path === '/api/workers') await route.fulfill({ json: registered ? [worker] : [] });
    else if (path === '/api/workers/worker-id/revoke') {
      enabled = false; await route.fulfill({ status: 204 });
    } else if (path === '/api/settings') await route.fulfill({ json: { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 } });
    else await route.fulfill({ json: [] });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Settings' }).click();
  await page.getByLabel('PC name').fill('Build PC');
  await page.getByRole('button', { name: 'Register PC' }).click();
  await expect(page.getByLabel('Worker token')).toHaveValue('sfw_test_once');
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Revoke' }).click();
  await expect(page.getByLabel('Worker token')).toHaveCount(0);
  await expect(page.getByText('revoked', { exact: false })).toBeVisible();
});
