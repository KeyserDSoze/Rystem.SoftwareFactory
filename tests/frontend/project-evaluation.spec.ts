import { expect, test } from '@playwright/test';

test('Evaluate saved design without offering apply or fork', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
    platforms: ['dotnet'], features: [{ id: 'stock', name: 'Stock', description: 'Manage stock', children: [] }],
    artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let run: { value: Record<string, unknown>; revision: number } | null = null;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
    else if (path === '/projects/' + id) result = project;
    else if (path === '/projects/' + id + '/work' && route.request().method() === 'POST') {
      expect(route.request().postDataJSON()).toMatchObject({ kind: 'design', mode: 'evaluate', choiceMode: 'off', featureId: null });
      run = { revision: 1, value: { id: 'run', kind: 'design', mode: 'evaluate', featureId: null, phase: 'review', round: 1, calls: 0,
        lineup: { creator: { id: 'analyst' }, reviewers: [{ id: 'reviewer' }], projectManager: { id: 'projectManager' } },
        ideas: [], versions: [{ round: 1, candidate: '{"features":[{"id":"stock"}]}', reviews: [], decision: null }] } };
      result = run;
    } else if (path === '/projects/' + id + '/work') result = run ? [run] : [];
    else if (path === '/work/run/step') {
      run = { revision: 2, value: { ...run!.value, phase: 'evaluated', calls: 2,
        versions: [{ round: 1, candidate: '{"features":[{"id":"stock"}]}', reviews: [],
          decision: { verdict: 'revise', score: 4, reason: 'Missing validation', actions: [] } }] } };
      result = run;
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  const panel = page.locator('.work-panel');
  await panel.getByText('Evaluate existing work').click();
  await panel.getByRole('button', { name: 'Start evaluation' }).click();
  await panel.getByRole('button', { name: 'Next step' }).click();
  await expect(panel.getByText('design · evaluation · evaluated', { exact: false })).toBeVisible();
  await expect(panel.getByRole('button', { name: 'Apply candidate' })).toHaveCount(0);
  await expect(panel.getByRole('button', { name: 'Fork or edit candidate' })).toHaveCount(0);
  await expect(panel.getByRole('button', { name: 'Cancel run' })).toHaveCount(0);
});
