import { expect, test } from '@playwright/test';

test('Complete design fields starts a separate reviewed session', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
    platforms: ['dotnet'], features: [{ id: 'stock', name: 'Stock', description: 'Manage stock', children: [] }],
    artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let run: unknown = null;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
    else if (path === '/projects/' + id) result = project;
    else if (path === '/projects/' + id + '/work' && route.request().method() === 'POST') {
      expect(route.request().postDataJSON()).toMatchObject({ kind: 'design', mode: 'complete-fields', revision: 1 });
      run = { revision: 1, value: { id: 'run', kind: 'design', mode: 'complete-fields', featureId: null,
        phase: 'create', round: 1, calls: 0, lineup: { creator: { id: 'analyst' }, reviewers: [{ id: 'reviewer' }],
          projectManager: { id: 'project-manager' } }, ideas: [], versions: [] } };
      result = run;
    } else if (path === '/projects/' + id + '/work') result = run ? [run] : [];
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  const panel = page.locator('.work-panel');
  await panel.getByRole('button', { name: 'Complete design fields' }).click();
  await expect(panel.getByText('design · field completion · create', { exact: false })).toBeVisible();
  await expect(panel.getByRole('button', { name: 'Next step' })).toBeVisible();
});
