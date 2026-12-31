import { expect, test } from '@playwright/test';

const id = '11111111-1111-4111-8111-111111111111';
const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
  platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
const defaults = { maxRepairs: 2, maxAiCalls: 100, autoApproveDesign: true, autoApproveScaffold: true,
  autoApplyTeamWork: true, choiceMode: 'off' };

test('Project autopilot defaults are saved and reloaded with their revision', async ({ page }) => {
  let prefs = { value: defaults, revision: 0 };
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/projects/' + id + '/autopilot/preferences') {
      if (route.request().method() === 'PUT') {
        const body = route.request().postDataJSON();
        expect(body.revision).toBe(0);
        prefs = { value: body.value, revision: 1 };
      }
      result = prefs;
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByLabel('AI call limit').fill('25');
  await page.getByLabel('Autopilot user choices', { exact: true }).selectOption('before-apply');
  await page.getByRole('button', { name: 'Save autopilot defaults' }).click();
  await expect(page.getByRole('status')).toHaveText('Autopilot defaults saved.');
  await page.getByLabel('AI call limit').fill('30');
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Reload defaults' }).click();
  await expect(page.getByLabel('AI call limit')).toHaveValue('25');
  await expect(page.getByLabel('Autopilot user choices', { exact: true })).toHaveValue('before-apply');
});

test('Copilot autopilot defaults require approval and can be undone', async ({ page }) => {
  let status = 'pending', sent = false;
  const session = { id: 'session', updatedAt: '2026-01-01T00:00:00Z', messages: [
    { role: 'user', text: 'Change defaults', tools: [] },
    { role: 'assistant', text: 'Review the proposal', tools: ['propose_autopilot_preferences'], proposalId: 'proposal' }
  ] };
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/projects/' + id + '/autopilot/preferences') result = { value: defaults, revision: 0 };
    else if (path === '/copilot/turn') { sent = true; result = { value: session, revision: 1 }; }
    else if (path === '/copilot/sessions') result = sent ? [session] : [];
    else if (path === '/projects/' + id + '/autopilot-preferences-proposals') result = sent ? [{
      id: 'proposal', projectId: id, status, baseRevision: 0, before: defaults, after: { ...defaults, maxAiCalls: 25 }
    }] : [];
    else if (path === '/copilot/autopilot-preferences-proposals/proposal/decide') {
      status = route.request().postDataJSON().undo ? 'reverted' : 'applied'; result = {};
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByRole('textbox', { name: 'Copilot message' }).fill('Change defaults');
  await page.getByRole('button', { name: 'Send' }).click();
  const proposal = page.locator('.proposal');
  await proposal.getByText('Preview changes').click();
  await expect(proposal.getByText(/"maxAiCalls": 25/)).toBeVisible();
  await proposal.getByRole('button', { name: 'Apply' }).click();
  await expect(page.getByText('Copilot updated the defaults. Reload to review them.')).toBeVisible();
  await proposal.getByRole('button', { name: 'Undo' }).click();
  await expect(proposal.getByText('reverted')).toBeVisible();
});
