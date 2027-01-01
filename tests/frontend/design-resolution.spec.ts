import { expect, test } from '@playwright/test';
import { id, project, source } from './design-resolution.fixture.ts';

test('Select findings from a current evaluation for a new resolution session', async ({ page }) => {
  let runs: unknown[] = [source];
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
    else if (path === '/projects/' + id) result = project;
    else if (path === '/projects/' + id + '/work' && route.request().method() === 'POST') {
      expect(route.request().postDataJSON()).toMatchObject({ kind: 'design', mode: 'resolve', revision: 1,
        sourceRunId: 'evaluation', sourceRunRevision: 7, findingIndexes: [1], featureId: null, choiceMode: 'off' });
      result = { revision: 1, value: { ...source.value, id: 'resolution', mode: 'resolve', phase: 'create', versions: [] } };
      runs = [result, source];
    } else if (path === '/projects/' + id + '/work') result = runs;
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  const panel = page.getByTestId('design-findings');
  const create = panel.getByRole('button', { name: 'Create resolution proposal' });
  await expect(create).toBeDisabled();
  await panel.getByRole('checkbox', { name: /Missing ownership rule/ }).check();
  await create.click();
  await expect(page.locator('.work-panel').getByText('design · resolution · create', { exact: false })).toBeVisible();
});

test('Stale evaluation cannot start resolution', async ({ page }) => {
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [{ ...project, revision: 2 }];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
    else if (path === '/projects/' + id) result = { ...project, revision: 2 };
    else if (path === '/projects/' + id + '/work') result = [source];
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  const panel = page.getByTestId('design-findings');
  await expect(panel.getByText('This evaluation no longer matches the current design revision.')).toBeVisible();
  await expect(panel.getByRole('checkbox').first()).toBeDisabled();
});
