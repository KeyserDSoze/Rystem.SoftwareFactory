import { expect, test } from '@playwright/test';
import { interruptedTrace } from './ai-trace-recovery.fixture.ts';

test('Settings distinguishes interrupted requests from completed attempts', async ({ page }) => {
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    const body = path === '/api/settings' ? { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 }
      : path === '/api/ai/traces' ? [interruptedTrace, { ...interruptedTrace, id: 'without-pending', pendingAttempt: null }] : [];
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Settings' }).click();
  await page.getByText('Request traces', { exact: true }).click();
  const trace = page.locator('details.job').filter({ hasText: interruptedTrace.id });
  await trace.locator('summary').click();
  await expect(trace.getByText(/Provider outcome is unknown/)).toBeVisible();
  await expect(trace.getByText(/Dispatch may have occurred · primary \/ model-a/)).toBeVisible();
  await expect(trace.getByText(/Last heartbeat/)).toBeVisible();
  const noPending = page.locator('details.job').filter({ hasText: 'without-pending' });
  await noPending.locator('summary').click();
  await expect(noPending.getByText(/Request completion is unknown/)).toBeVisible();
});
