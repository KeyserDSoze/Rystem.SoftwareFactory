import { expect, test } from '@playwright/test';
import { id, examples, projectFor, evaluation, type Kind } from './artifact-work.fixture.ts';

for (const [kind, mode] of [['scaffold', 'complete'], ['tests', 'refine'], ['code', 'rewrite'], ['code', 'evaluate']] as const) {
  test(kind + ' starts selected-file ' + mode, async ({ page }) => {
    const project = projectFor(kind);
    let run: unknown = null;
    await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let result: unknown = [];
      if (path === '/projects') result = [project];
      else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
      else if (path === '/projects/' + id) result = project;
      else if (path === '/projects/' + id + '/work' && route.request().method() === 'POST') {
        expect(route.request().postDataJSON()).toMatchObject({ kind, mode, revision: 3, featureId: null, choiceMode: 'off',
          artifactPaths: [examples[kind].path], ...(mode === 'refine' || mode === 'rewrite' ? { objective: 'Clarify behavior' } : {}) });
        run = { revision: 1, value: { ...evaluation(kind).value, id: 'new-run', mode, phase: mode === 'evaluate' ? 'review' : 'create', versions: [] } };
        result = run;
      } else if (path === '/projects/' + id + '/work') result = run ? [run] : [];
      await route.fulfill({ json: result });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    const panel = page.locator('.work-panel');
    await panel.getByText('Work on selected files').click();
    await panel.getByLabel('Work mode').selectOption(mode);
    const start = panel.getByRole('button', { name: 'Start selected-file session' });
    await expect(start).toBeDisabled();
    await panel.getByRole('checkbox', { name: examples[kind].path, exact: true }).check();
    if (mode === 'refine' || mode === 'rewrite') {
      await expect(start).toBeDisabled();
      await panel.getByLabel('File revision objective').fill('Clarify behavior');
    }
    await start.click();
    await expect(panel.getByText(kind + ' · ', { exact: false }).last()).toBeVisible();
  });
}

test('Resolve findings only in files covered by the evaluation', async ({ page }) => {
  const kind: Kind = 'tests', project = projectFor(kind), source = evaluation(kind);
  let runs: unknown[] = [source];
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
    else if (path === '/projects/' + id) result = project;
    else if (path === '/projects/' + id + '/work' && route.request().method() === 'POST') {
      expect(route.request().postDataJSON()).toMatchObject({ kind, mode: 'resolve', sourceRunId: 'evaluation',
        sourceRunRevision: 7, findingIndexes: [0], artifactPaths: [examples[kind].path] });
      result = { revision: 1, value: { ...source.value, id: 'resolution', mode: 'resolve', phase: 'create', versions: [] } };
      runs = [result, source];
    } else if (path === '/projects/' + id + '/work') result = runs;
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  const panel = page.getByTestId('design-findings');
  await expect(panel.getByText('Resolve file findings')).toBeVisible();
  await expect(panel.getByRole('checkbox', { name: examples[kind].other })).toHaveCount(0);
  await panel.getByRole('checkbox', { name: /Missing behavior/ }).check();
  const start = panel.getByRole('button', { name: 'Create resolution proposal' });
  await expect(start).toBeDisabled();
  await panel.getByRole('checkbox', { name: examples[kind].path, exact: true }).check();
  await start.click();
  await expect(page.locator('.work-panel').getByText('tests · resolution · create', { exact: false })).toBeVisible();
});
