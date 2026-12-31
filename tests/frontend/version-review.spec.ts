import { expect, test } from '@playwright/test';
import { current, historical, diff, proposal, id } from './version-review.fixture.ts';

test('Compare revisions and approve or undo a file regeneration', async ({ page }) => {
  let project = { value: current, revision: 3 };
  let saved: typeof proposal[] = [];
  let explanations = 0, regenerations = 0;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const url = new URL(route.request().url()), path = url.pathname.replace('/api', '');
    let body: unknown = [];
    if (path === '/projects') body = [project];
    else if (path === '/projects/' + id) body = project;
    else if (path === '/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path.endsWith('/autopilot')) body = null;
    else if (path.endsWith('/versions')) body = [{ revision: 2, stage: 'RedVerified', savedAt: '2026-01-01T10:00:00Z' }];
    else if (path.endsWith('/versions/2')) body = { project: historical };
    else if (path.endsWith('/version-comparison')) body = diff;
    else if (path.endsWith('/version-comparison/proposals')) body = saved;
    else if (path.endsWith('/version-comparison/explain')) {
      explanations++; expect(route.request().postDataJSON()).toMatchObject({ revision: 3, from: 2, to: 3, path: 'src/Stock.cs' });
      body = 'The current implementation handles more cases.';
    } else if (path.endsWith('/version-comparison/regenerate')) {
      regenerations++; expect(route.request().postDataJSON()).toMatchObject({ revision: 3, from: 2, path: 'src/Stock.cs' });
      saved = [proposal]; body = proposal;
    } else if (path === '/copilot/proposals/proposal/decide') {
      const action = route.request().postDataJSON();
      saved = [{ ...proposal, status: action.undo ? 'reverted' : 'applied' }];
      project = { value: { ...current, stage: action.undo ? 'GreenVerified' : 'CodeReady' }, revision: action.undo ? 5 : 4 };
      body = project;
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByLabel('Project version').selectOption('2');
  const panel = page.locator('.job').filter({ has: page.getByRole('heading', { name: 'Assisted version review' }) });
  await panel.getByLabel('File for AI review').selectOption('src/Stock.cs');
  await panel.getByLabel('Review instructions').fill('Compare behavior and improve the file');
  await panel.getByRole('button', { name: 'Explain comparison' }).click();
  await expect(panel.getByText('The current implementation handles more cases.')).toBeVisible();
  await panel.getByRole('button', { name: 'Propose file regeneration' }).click();
  await expect(panel.getByText('regenerated implementation')).toBeVisible();
  await panel.getByRole('button', { name: 'Apply' }).click();
  await expect(panel.getByRole('button', { name: 'Undo' })).toBeVisible();
  await panel.getByRole('button', { name: 'Undo' }).click();
  await expect(panel.getByText('reverted', { exact: true }).last()).toBeVisible();
  expect(explanations).toBe(1); expect(regenerations).toBe(1);
});
