import { expect, test } from '@playwright/test';

const id = '11111111-1111-4111-8111-111111111111';
const project = { value: { id, name: 'Example', brief: 'A project', suiteId: null, stage: 'DesignReady',
  platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };

test('Copilot uses the selected project and requires a decision for a proposal', async ({ page }) => {
  let proposed = false;
  let applied = false;
  let context: unknown;
  const session = { id: 'session', updatedAt: '2026-01-01T00:00:00Z', messages: [
    { role: 'user', text: 'Improve the design', tools: [] },
    { role: 'assistant', text: 'Review the proposal', tools: ['propose_design'], proposalId: 'proposal' }
  ] };
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
    else if (path === '/copilot/turn') {
      context = route.request().postDataJSON().context; proposed = true;
      result = { value: session, revision: 1 };
    } else if (path === '/copilot/sessions') result = proposed ? [session] : [];
    else if (path === '/projects/' + id + '/proposals') result = proposed ? [{
      id: 'proposal', description: 'Replace feature design', status: applied ? 'applied' : 'pending',
      beforeStage: 'DesignReady', afterStage: 'DesignReady', beforeFeatures: [], afterFeatures: [], changes: []
    }] : [];
    else if (path === '/copilot/proposals/proposal/decide') {
      expect(route.request().postDataJSON()).toEqual({ undo: false, reject: false });
      applied = true; result = project;
    } else if (path.endsWith('/autopilot')) result = null;
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Example/ }).click();
  await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByRole('textbox', { name: 'Copilot message' }).fill('Improve the design');
  await page.getByRole('button', { name: 'Send' }).click();
  await expect(page.getByText('Replace feature design')).toBeVisible();
  expect(context).toEqual({ page: 'project', projectId: id, artifactPath: null });
  await expect(page.getByText('pending', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Apply' }).click();
  await expect(page.getByRole('button', { name: 'Undo' })).toBeVisible();
});

test('AI teams can configure a task squad', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: 'AI teams' }).click();
  await expect(page.getByRole('heading', { name: 'Task squads' })).toBeVisible();
  await page.getByRole('button', { name: 'Add squad' }).click();
  await expect(page.getByText(/Available roles/)).toBeVisible();
});
