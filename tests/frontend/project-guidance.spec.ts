import { expect, test } from '@playwright/test';

test('Project guidance is saved with its revision and can be reloaded', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let guidance = { value: { text: '' }, revision: 0 };
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let body: unknown = [];
    if (path === '/api/projects') body = [project];
    else if (path === '/api/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/api/projects/' + id + '/guidance') {
      if (route.request().method() === 'PUT') {
        expect(route.request().postDataJSON()).toEqual({ text: 'Use PostgreSQL', revision: 0 });
        guidance = { value: { text: 'Use PostgreSQL' }, revision: 1 };
      }
      body = guidance;
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('Standing project guidance', { exact: true }).click();
  await page.getByRole('textbox', { name: 'Project guidance', exact: true }).fill('Use PostgreSQL');
  await page.getByRole('button', { name: 'Save guidance' }).click();
  await expect(page.getByRole('status')).toHaveText('Guidance saved.');
  await page.getByRole('button', { name: 'Reload guidance' }).click();
  await expect(page.getByRole('textbox', { name: 'Project guidance', exact: true })).toHaveValue('Use PostgreSQL');
});
