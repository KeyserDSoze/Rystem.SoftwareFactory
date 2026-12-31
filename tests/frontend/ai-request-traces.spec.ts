import { expect, test } from '@playwright/test';
import { exampleTrace } from './ai-request-traces.fixture.ts';

test('Settings shows the attempts belonging to a request', async ({ page }) => {
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    const body = path === '/api/settings' ? { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 }
      : path === '/api/ai/traces' ? [exampleTrace] : [];
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Settings' }).click();
  await page.getByText('Request traces', { exact: true }).click();
  await page.locator('details.job summary').filter({ hasText: 'analysis' }).click();
  await expect(page.getByText(/Target 0 · attempt 0 · primary \/ model-a · http-429/)).toBeVisible();
  await expect(page.getByText(/Retry scheduled/)).toBeVisible();
  await expect(page.getByText(/Target 0 · attempt 1 · primary \/ model-a · succeeded/)).toBeVisible();
});
