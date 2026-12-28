import { expect, test } from '@playwright/test';

test('source pages are read only on request and selected for review', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let reads = 0;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let body: unknown = [];
    if (path === '/api/projects') body = [project];
    else if (path === '/api/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path.endsWith('/autopilot')) body = null;
    else if (path.endsWith('/research/read-page')) {
      reads++;
      expect(route.request().postDataJSON()).toEqual({ url: 'https://docs.example.com/page' });
      body = { url: 'https://docs.example.com/page', evidence: 'Stock is counted.' };
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('Research and sources').click();
  const reader = page.getByText('Read a source page', { exact: true }).locator('..');
  await reader.getByLabel('HTTPS URL').fill('https://docs.example.com/page');
  expect(reads).toBe(0);
  await reader.getByRole('button', { name: 'Read URL' }).click();
  await expect(reader.getByText('Stock is counted.')).toBeVisible();
  expect(reads).toBe(1);
  await reader.getByRole('button', { name: 'Use page text' }).click();
  await expect(page.getByLabel('Source evidence')).toHaveValue('Stock is counted.');
});
