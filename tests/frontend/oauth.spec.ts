import { expect, test } from '@playwright/test';

test('OAuth connections require explicit authorization and disconnect', async ({ page }) => {
  let connected = false;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    if (path === '/api/oauth/google/disconnect') {
      connected = false; await route.fulfill({ status: 204 }); return;
    }
    let body: unknown = [];
    if (path === '/api/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    if (path === '/api/oauth') body = [{ provider: 'google', configured: true, connected, expiresAt: null }];
    if (path === '/api/oauth/google/begin') {
      connected = true; body = { url: 'https://accounts.google.com/o/oauth2/v2/auth?state=test', expiresAt: new Date().toISOString() };
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/'); await page.getByRole('button', { name: 'Settings' }).click();
  await page.getByRole('button', { name: 'Authorize', exact: true }).click();
  await expect(page.getByRole('link', { name: 'Open authorization page' })).toHaveAttribute('href', /accounts\.google\.com/);
  await page.getByRole('button', { name: 'Refresh status' }).click();
  page.once('dialog', d => void d.accept());
  await page.getByRole('button', { name: 'Disconnect' }).click();
  await expect(page.getByText('Disconnected', { exact: false })).toBeVisible();
});
