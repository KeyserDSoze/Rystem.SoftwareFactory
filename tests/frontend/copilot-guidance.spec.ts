import { expect, test } from '@playwright/test';

test('Guidance proposals show a preview and support apply and undo', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let status = 'pending', sent = false;
  const session = { id: 'session', updatedAt: '2026-01-01T00:00:00Z', messages: [
    { role: 'user', text: 'Update guidance', tools: [] },
    { role: 'assistant', text: 'Review the proposal', tools: ['propose_guidance'], proposalId: 'proposal' }
  ] };
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/copilot/turn') { sent = true; result = { value: session, revision: 1 }; }
    else if (path === '/copilot/sessions') result = sent ? [session] : [];
    else if (path === '/projects/' + id + '/guidance-proposals') result = sent ? [{
      id: 'proposal', projectId: id, status, baseRevision: 1, before: { text: 'Use DDD' }, after: { text: 'Use PostgreSQL' }
    }] : [];
    else if (path === '/copilot/guidance-proposals/proposal/decide') {
      const decision = route.request().postDataJSON();
      expect(decision.reject).toBe(false);
      status = decision.undo ? 'reverted' : 'applied'; result = { value: { text: status === 'applied' ? 'Use PostgreSQL' : 'Use DDD' }, revision: 2 };
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByRole('textbox', { name: 'Copilot message' }).fill('Update guidance');
  await page.getByRole('button', { name: 'Send' }).click();
  const proposal = page.locator('.proposal');
  await expect(proposal).toBeVisible();
  await proposal.getByText('Preview changes').click();
  await expect(proposal.getByText('Use PostgreSQL')).toBeVisible();
  await proposal.getByRole('button', { name: 'Apply' }).click();
  await proposal.getByRole('button', { name: 'Undo' }).click();
  await expect(proposal.getByText('reverted')).toBeVisible();
});
