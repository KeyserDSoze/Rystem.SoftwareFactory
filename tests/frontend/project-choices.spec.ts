import { expect, test } from '@playwright/test';

for (const mode of ['before-apply', 'loop']) test('Project choices submit the selected alternative in ' + mode, async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let resolved = false;
  const run = { revision: 8, value: { id: 'run', kind: 'design', featureId: null, phase: 'awaiting-choice',
    choiceMode: mode, round: 1, calls: 5, lineup: { creator: { id: 'analyst' }, reviewers: [], projectManager: { id: 'manager' } },
    ideas: [], versions: [{ round: 1, candidate: '{"features":[]}', reviews: [], decision: { verdict: 'approve', score: 9,
      reason: 'Ready', actions: [], choices: [{ question: 'Which storage?', alternatives: ['PostgreSQL', 'SQLite'], recommended: 0 }] } }] } };
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let body: unknown = [];
    if (path === '/api/projects') body = [project];
    else if (path === '/api/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/api/projects/' + id + '/autopilot') body = { status: 'waiting', repairs: 0, maxRepairs: 1 };
    else if (path === '/api/projects/' + id + '/work') body = [resolved ? {
      ...run, revision: 9, value: { ...run.value, phase: 'create', round: 2,
        choiceAnswers: [{ round: 1, question: 'Which storage?', answer: 'SQLite', recommended: false }] }
    } : run];
    else if (path === '/api/work/run/choices/resolve') {
      expect(route.request().postDataJSON()).toEqual({ revision: 8, selections: [{ question: 0, alternative: 1, custom: null }] });
      resolved = true; body = {};
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  const panel = page.locator('.work-panel');
  await expect(panel.getByRole('heading', { name: 'Project choices' })).toBeVisible();
  await expect(panel.getByRole('button', { name: 'Apply candidate' })).toHaveCount(0);
  await panel.getByLabel('Which storage?').selectOption('1');
  await panel.getByRole('button', { name: 'Confirm choices' }).click();
  await expect(panel.getByText('Which storage? · SQLite')).toBeVisible();
  expect(resolved).toBe(true);
});
