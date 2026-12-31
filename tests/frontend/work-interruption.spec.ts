import { expect, test } from '@playwright/test';

test('Cancel remains available while a work step is running', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let run = { revision: 1, value: { id: 'run', kind: 'design', featureId: null, phase: 'create', round: 1, calls: 0,
    lineup: { creator: { id: 'analyst' }, reviewers: [{ id: 'reviewer' }], projectManager: { id: 'manager' } },
    ideas: [], versions: [] } };
  let finishStep!: () => void;
  const cancelled = new Promise<void>(resolve => { finishStep = resolve; });
  let stepStarted!: () => void;
  const started = new Promise<void>(resolve => { stepStarted = resolve; });
  let steps = 0;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
    else if (path === '/projects/' + id) result = project;
    else if (path === '/projects/' + id + '/work') result = route.request().method() === 'POST' ? run : [run];
    else if (path === '/work/run') result = run;
    else if (path === '/work/run/step') {
      steps++; stepStarted(); await cancelled; result = run;
    } else if (path === '/work/run/cancel') {
      expect(route.request().postDataJSON().revision).toBe(1);
      run = { ...run, revision: 2, value: { ...run.value, phase: 'cancelled' } };
      result = run; finishStep();
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  const panel = page.locator('.work-panel');
  await panel.getByRole('button', { name: 'Start design' }).click();
  await panel.getByRole('button', { name: 'Run to decision' }).click();
  await started;
  await expect(panel.getByRole('button', { name: 'Cancel run' })).toBeEnabled();
  await panel.getByRole('button', { name: 'Cancel run' }).click();
  await expect(panel.getByText('design · cancelled')).toBeVisible();
  expect(steps).toBe(1);
});
