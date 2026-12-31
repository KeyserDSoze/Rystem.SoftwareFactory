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
    else if (path.endsWith('/research/search-providers')) body = ['brave', 'tavily'];
    else if (path.endsWith('/research/search')) {
      searches++; expect(route.request().postDataJSON()).toEqual({ query: 'stock units', providers: ['brave', 'tavily'] });
      body = [{ url: 'https://example.com/spec', evidence: 'Integer units' }];
    } else if (path.endsWith('/research/check-source')) {
      expect(route.request().postDataJSON()).toEqual({ url: 'https://example.com/spec', evidence: 'Integer units' });
      body = { result: 'matched' };
    } else if (path === '/work/run/research/resolve') {
      approvals++; expect(route.request().postDataJSON()).toMatchObject({ revision: 4, approve: true,
        finding: 'Use integers', sources: [{ url: 'https://example.com/spec', evidence: 'Integer units' }], reason: 'Checked', verifySources: true });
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
  await panel.getByRole('button', { name: 'Check source text' }).click();
  await expect(panel.getByText('Text found. It will be checked again on approval.')).toBeVisible();
  await panel.getByLabel('Finding to approve').fill('Use integers');
  await panel.getByLabel('Decision reason').fill('Checked');
  await panel.getByRole('button', { name: 'Approve evidence and continue' }).click();
  await expect.poll(() => approvals).toBe(1);
  expect(searches).toBe(1);
});

test('Research findings show source checks and retain human approval', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let note = { id: 'note', topic: 'Stock', finding: 'Use integers', status: 'pending', decision: null,
    sources: [{ url: 'https://example.com/spec', evidence: 'Integer units' }],
    sourceChecks: [] as { sourceIndex: number; result: string; checkedAt: string; pageTextSha256: string }[] };
  let revision = 1;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let body: unknown = [];
    if (path === '/projects') body = [project];
    else if (path === '/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/projects/' + id + '/research') body = [{ value: note, revision }];
    else if (path === '/research/note/verify-source') {
      expect(route.request().postDataJSON()).toEqual({ revision: 1, sourceIndex: 0 });
      note = { ...note, sourceChecks: [{ sourceIndex: 0, result: 'matched', checkedAt: '2026-01-01T10:00:00Z', pageTextSha256: 'hash' }] };
      revision = 2; body = { value: note, revision };
    } else if (path === '/research/note/decide') {
      expect(route.request().postDataJSON()).toEqual({ revision: 2, approve: true, reason: 'Reviewed' });
      note = { ...note, status: 'approved' }; revision = 3; body = { value: note, revision };
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('Research and sources', { exact: false }).first().click();
  await page.getByRole('button', { name: 'Check source text' }).click();
  await expect(page.getByText('Text found in page', { exact: false })).toBeVisible();
  await page.getByLabel('Decision reason').fill('Reviewed');
  await page.getByRole('button', { name: 'Approve', exact: true }).click();
  await expect(page.getByText('Stock · approved')).toBeVisible();
});

test('Search discloses provider order and preserves selected source attribution', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let searches = 0, saved = false;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let body: unknown = [];
    if (path === '/projects') body = [project];
    else if (path === '/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path.endsWith('/research/search-providers')) body = ['brave', 'tavily'];
    else if (path.endsWith('/research/search')) {
      searches++; expect(route.request().postDataJSON()).toEqual({ query: 'stock units', providers: ['brave', 'tavily'] });
      body = [{ url: 'https://example.com/spec', evidence: 'Integer units', provider: 'tavily' }];
    } else if (path === '/projects/' + id + '/research' && route.request().method() === 'POST') {
      saved = true;
      expect(route.request().postDataJSON().sources).toEqual([{ url: 'https://example.com/spec', evidence: 'Integer units', provider: 'tavily' }]);
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('Research and sources', { exact: false }).first().click();
  await expect(page.getByText('Provider order · brave → tavily')).toBeVisible();
  expect(searches).toBe(0);
  await page.getByLabel('Public query').fill('stock units');
  await page.getByRole('button', { name: 'Send search' }).click();
  await expect(page.getByText('https://example.com/spec · tavily')).toBeVisible();
  await page.getByRole('button', { name: 'Use source' }).click();
  const form = page.locator('form').filter({ has: page.getByRole('button', { name: 'Propose research' }) });
  await form.getByLabel('Topic', { exact: true }).fill('Stock');
  await form.getByLabel('Finding, leave empty for AI synthesis').fill('Use integers');
  await form.getByRole('button', { name: 'Propose research' }).click();
  await expect.poll(() => saved).toBe(true);
});
