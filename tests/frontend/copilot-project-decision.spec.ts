import { expect, test } from '@playwright/test';

test('Project decision proposals require approval and can be undone', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  const session = { id: 'session', updatedAt: '2026-01-01T00:00:00Z', messages: [
    { role: 'user', text: 'Record storage decision', tools: [] },
    { role: 'assistant', text: 'Review the note', tools: ['propose_project_decision'], proposalId: 'proposal' }
  ] };
  let sent = false, status = 'pending';
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let body: unknown = [];
    if (path === '/projects') body = [project];
    else if (path === '/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/copilot/turn') { sent = true; body = { value: session, revision: 1 }; }
    else if (path === '/copilot/sessions') body = sent ? [session] : [];
    else if (path === '/projects/' + id + '/decision-proposals') body = sent ? [{
      id: 'proposal', projectId: id, status, topic: 'Storage', decision: 'open', reason: 'Review retention with the team.'
    }] : [];
    else if (path === '/copilot/decision-proposals/proposal/decide') {
      const action = route.request().postDataJSON();
      status = action.undo ? 'reverted' : action.reject ? 'rejected' : 'applied'; body = { status };
    } else if (path === '/projects/' + id + '/decisions') body = status === 'applied' ? [{ topic: 'Storage', decision: 'open', reason: 'Review retention with the team.' }] : [];
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByRole('textbox', { name: 'Copilot message' }).fill('Record storage decision');
  await page.getByRole('button', { name: 'Send' }).click();
  const proposal = page.locator('.proposal');
  await expect(proposal.getByText('Storage · open')).toBeVisible();
  await proposal.getByRole('button', { name: 'Apply' }).click();
  await expect(proposal.getByText('applied')).toBeVisible();
  await proposal.getByRole('button', { name: 'Undo' }).click();
  await expect(proposal.getByText('reverted')).toBeVisible();
  expect(status).toBe('reverted');
});
