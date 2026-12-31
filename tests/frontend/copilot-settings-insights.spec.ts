import { expect, test } from '@playwright/test';

test('Settings exposes cost questions and allows disabling the usage reader', async ({ page }) => {
  let disabled: string[] = [];
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let body: unknown = [];
    if (path === '/api/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/api/copilot/tools') body = [
      { id: 'app_settings', scope: 'settings', description: 'Read safe settings.', proposes: false },
      { id: 'ai_usage_insights', scope: 'settings', description: 'Summarize AI usage.', proposes: false }
    ];
    else if (path === '/api/copilot/pages/settings') body = { suggestionsEn: ['Summarize AI costs this month'], suggestionsIt: [] };
    else if (path === '/api/copilot/preferences') {
      if (route.request().method() === 'PUT') disabled = route.request().postDataJSON().value.disabled;
      body = { value: { disabled }, revision: 1 };
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Settings' }).click();
  const tool = page.getByRole('checkbox', { name: /ai_usage_insights/ });
  await expect(tool).toBeChecked();
  await tool.uncheck();
  await page.getByRole('button', { name: 'Save tools' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Saved' })).toBeVisible();
  expect(disabled).toEqual(['ai_usage_insights']);
  await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByRole('button', { name: 'Summarize AI costs this month' }).click();
  await expect(page.getByRole('textbox', { name: 'Copilot message' })).toHaveValue('Summarize AI costs this month');
});
