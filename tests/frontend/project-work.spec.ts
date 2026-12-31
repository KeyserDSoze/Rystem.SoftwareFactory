import { expect, test } from '@playwright/test';

test('work candidates are reviewed before applying', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  let project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let run: { value: Record<string, unknown>; revision: number } | null = null;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    const method = route.request().method();
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
    else if (path === '/projects/' + id) result = project;
    else if (path === '/projects/' + id + '/work' && method === 'POST') {
      expect(route.request().postDataJSON().kind).toBe('design');
      run = { revision: 1, value: { id: 'run', kind: 'design', featureId: null, phase: 'create', round: 1, calls: 0,
        lineup: { creator: { id: 'analyst' }, reviewers: [{ id: 'reviewer' }], projectManager: { id: 'projectManager' } },
        ideas: [], versions: [] } };
      result = run;
    } else if (path === '/projects/' + id + '/work') result = run ? [run] : [];
    else if (path === '/work/run/step') {
      run = { revision: 2, value: { ...run!.value, phase: 'awaiting-approval', calls: 3,
        guidanceHistory: [{ firstCall: 1, phase: 'create', round: 1, guidance: { revision: 2, text: 'Use DDD' } }],
        versions: [{ round: 1, candidate: '{"features":[]}', reviews: [], decision: { verdict: 'approve', score: 9 } }] } };
      result = run;
    } else if (path === '/work/run/apply') {
      expect(route.request().postDataJSON().revision).toBe(2);
      run = { revision: 3, value: { ...run!.value, phase: 'applied' } };
      project = { ...project, revision: 2 }; result = run;
    } else if (path === '/ai/usage') result = [];
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  const panel = page.locator('.work-panel');
  await expect(panel.getByRole('heading', { name: 'Project team workspace' })).toBeVisible();
  await panel.getByRole('button', { name: 'Start design' }).click();
  await panel.getByRole('button', { name: 'Next step' }).click();
  await expect(panel.getByRole('button', { name: 'Apply candidate' })).toBeVisible();
  await panel.getByText('Guidance history').click();
  await expect(panel.getByText('Use DDD')).toBeVisible();
  await panel.getByRole('button', { name: 'Apply candidate' }).click();
  await expect(panel.getByText('design · applied', { exact: false })).toBeVisible();
});
