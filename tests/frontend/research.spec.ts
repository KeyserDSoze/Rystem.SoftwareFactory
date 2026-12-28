import { expect, test } from '@playwright/test';

test('projectManager research requires explicit public search and evidence approval', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let run = { revision: 4, value: { id: 'run', kind: 'design', featureId: null, phase: 'awaiting-research',
    round: 1, calls: 5, lineup: { creator: { id: 'analyst' }, reviewers: [{ id: 'reviewer' }], projectManager: { id: 'projectManager' } },
    ideas: [], versions: [], research: [{ request: { query: 'stock units', reason: 'Confirm units' }, noteId: null, outcome: 'pending' }] } };
  let searches = 0, approvals = 0;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let body: unknown = [];
    if (path === '/projects') body = [project];
    else if (path === '/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path.endsWith('/autopilot')) body = null;
    else if (path === '/projects/' + id + '/work') body = [run];
    else if (path.endsWith('/research/search')) {
      searches++; expect(route.request().postDataJSON()).toEqual({ query: 'stock units' });
      body = [{ url: 'https://example.com/spec', evidence: 'Integer units' }];
    } else if (path === '/work/run/research/resolve') {
      approvals++; expect(route.request().postDataJSON()).toMatchObject({ revision: 4, approve: true,
        finding: 'Use integers', sources: [{ url: 'https://example.com/spec', evidence: 'Integer units' }], reason: 'Checked' });
      run = { ...run, revision: 5, value: { ...run.value, phase: 'decide' } }; body = run;
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  const panel = page.locator('.work-panel');
  await expect(panel.getByRole('heading', { name: 'Project manager research request' })).toBeVisible();
  expect(searches).toBe(0);
  await panel.getByRole('button', { name: 'Send search' }).click();
  await panel.getByRole('button', { name: 'Use source' }).click();
  await panel.getByLabel('Finding to approve').fill('Use integers');
  await panel.getByLabel('Decision reason').fill('Checked');
  await panel.getByRole('button', { name: 'Approve evidence and continue' }).click();
  await expect.poll(() => approvals).toBe(1);
  expect(searches).toBe(1);
});
