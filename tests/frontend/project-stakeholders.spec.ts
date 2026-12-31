import { expect, test } from '@playwright/test';

test('Stakeholders can be edited and Copilot proposals applied and undone', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  const persona = { id: 'operator', name: 'Operator', role: 'Warehouse staff', goals: ['Count stock'], constraints: [] };
  let saved: typeof persona[] = [], revision = 0, status = 'pending', sent = false;
  const session = { id: 'session', updatedAt: '2026-01-01T00:00:00Z', messages: [
    { role: 'user', text: 'Add operator', tools: [] },
    { role: 'assistant', text: 'Review the proposal', tools: ['propose_stakeholders'], proposalId: 'proposal' }
  ] };
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/projects/' + id + '/stakeholders') {
      if (route.request().method() === 'PUT') {
        const body = route.request().postDataJSON(); expect(body.revision).toBe(revision);
        saved = body.personas; revision++;
      }
      result = { value: { personas: saved }, revision };
    } else if (path === '/copilot/turn') { sent = true; result = { value: session, revision: 1 }; }
    else if (path === '/copilot/sessions') result = sent ? [session] : [];
    else if (path === '/projects/' + id + '/stakeholder-proposals') result = sent ? [{
      id: 'proposal', projectId: id, status, baseRevision: revision, before: { personas: [] }, after: { personas: [persona] }
    }] : [];
    else if (path === '/copilot/stakeholder-proposals/proposal/decide') {
      status = route.request().postDataJSON().undo ? 'reverted' : 'applied';
      saved = status === 'applied' ? [persona] : []; revision++; result = { value: { personas: saved }, revision };
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('Project stakeholders', { exact: true }).click();
  const editor = page.locator('details.job').filter({ has: page.getByText('Project stakeholders', { exact: true }) });
  await editor.getByRole('button', { name: 'Add persona' }).click();
  await editor.getByLabel('Name', { exact: true }).fill('Supervisor');
  await editor.getByLabel('Role', { exact: true }).fill('Inventory manager');
  await editor.getByLabel('Goals, one per line').fill('Review counts');
  await editor.getByRole('button', { name: 'Save stakeholders' }).click();
  await expect(editor.getByRole('status')).toHaveText('Stakeholders saved.');
  await editor.getByRole('button', { name: 'Reload stakeholders' }).click();
  await expect(editor.getByLabel('Name', { exact: true })).toHaveValue('Supervisor');
  await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByRole('textbox', { name: 'Copilot message' }).fill('Add operator');
  await page.getByRole('button', { name: 'Send' }).click();
  const proposal = page.locator('.proposal');
  await proposal.getByText('Preview changes').click();
  await expect(proposal.getByText(/Warehouse staff/)).toBeVisible();
  await proposal.getByRole('button', { name: 'Apply' }).click();
  await proposal.getByRole('button', { name: 'Undo' }).click();
  await expect(proposal.getByText('reverted')).toBeVisible();
});
