import { expect, test } from '@playwright/test';

test('AI routing reader can be disabled in Copilot settings', async ({ page }) => {
  let disabled: string[] = [];
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let body: unknown = [];
    if (path === '/api/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/api/copilot/tools') body = [{ id: 'ai_routing', scope: 'settings', description: 'Read AI task routes.', proposes: false }];
    else if (path === '/api/copilot/preferences') {
      if (route.request().method() === 'PUT') disabled = route.request().postDataJSON().value.disabled;
      body = { value: { disabled }, revision: 1 };
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Settings' }).click();
  const tool = page.getByRole('checkbox', { name: /ai_routing/ });
  await expect(tool).toBeChecked();
  await tool.uncheck();
  await page.getByRole('button', { name: 'Save tools' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Saved' })).toBeVisible();
  expect(disabled).toEqual(['ai_routing']);
});
