import { expect, test } from '@playwright/test';

for (const mode of ['refine', 'rewrite'] as const) {
  test('Start a design ' + mode + ' with an objective', async ({ page }) => {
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
        expect(route.request().postDataJSON()).toMatchObject({ kind: 'design', mode, revision: 1,
          objective: 'Clarify inventory limits', choiceMode: 'off', featureId: 'stock' });
        run = { revision: 1, value: { id: 'run', kind: 'design', mode, featureId: 'stock',
          objective: 'Clarify inventory limits', phase: 'create', round: 1, calls: 0,
          lineup: { creator: { id: 'analyst' }, reviewers: [{ id: 'reviewer' }], projectManager: { id: 'project-manager' } },
          ideas: [], versions: [] } };
        result = run;
      } else if (path === '/projects/' + id + '/work') result = run ? [run] : [];
      await route.fulfill({ json: result });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    const panel = page.locator('.work-panel');
    await panel.getByLabel('Feature scope').selectOption('stock');
    await panel.getByText('Refine or rewrite design').click();
    await panel.getByLabel('Revision mode').selectOption(mode);
    const start = panel.getByRole('button', { name: 'Start design revision' });
    await expect(start).toBeDisabled();
    await panel.getByLabel('Revision objective').fill('Clarify inventory limits');
    await start.click();
    await expect(panel.getByText('design · ' + (mode === 'refine' ? 'refinement' : 'rewrite') + ' · create', { exact: false })).toBeVisible();
  });
}
