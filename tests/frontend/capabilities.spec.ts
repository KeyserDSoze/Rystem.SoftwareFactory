import { expect, test } from '@playwright/test';

test('Tool capability checks require confirmation', async ({ page }) => {
  let tested = false;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let body: unknown = [];
    if (path === '/api/settings') body = { value: { language: 'en', integrations: [
      { id: 'model', baseUrl: 'https://api.example.com', model: 'chat', secretId: 'key' }
    ], routes: {}, roles: [] }, revision: 1 };
    if (path === '/api/ai/capabilities/probe') {
      expect(route.request().postDataJSON()).toEqual({ integrationId: 'model', testTools: true });
      tested = true; body = { integrationId: 'model', model: 'chat', metadata: 'available', tools: 'confirmed',
        contextTokens: 32000, outputTokens: 4000, at: new Date().toISOString() };
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/'); await page.getByRole('button', { name: 'Settings' }).click();
  page.once('dialog', d => void d.accept());
  await page.getByRole('button', { name: 'Test tools' }).click();
  await expect(page.getByText(/confirmed/)).toBeVisible();
  expect(tested).toBe(true);
});
