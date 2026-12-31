import { expect, test } from '@playwright/test';

test('Global preset changes show only changed settings and support undo', async ({ page }) => {
  let sent = false, status = 'pending';
  const session = { id: 'session', updatedAt: '2026-01-01T00:00:00Z', messages: [
    { role: 'user', text: 'Change default', tools: [] },
    { role: 'assistant', text: 'Review the proposal', tools: ['propose_team_presets'], proposalId: 'proposal' }
  ] };
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
    else if (path === '/copilot/turn') { sent = true; result = { value: session, revision: 1 }; }
    else if (path === '/copilot/sessions') result = sent ? [session] : [];
    else if (path === '/copilot/team-proposals') result = sent ? [{ id: 'proposal', status,
      beforeRoles: [], afterRoles: [], beforeSquads: [], afterSquads: [],
      beforePresets: [{ id: 'fast', name: 'Fast' }], afterPresets: [{ id: 'fast', name: 'Quick' }],
      beforeDefaults: {}, afterDefaults: { design: 'fast' } }] : [];
    else if (path === '/copilot/team-proposals/proposal/decide') {
      status = route.request().postDataJSON().undo ? 'reverted' : 'applied'; result = {};
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'AI teams' }).click();
  await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByRole('textbox', { name: 'Copilot message' }).fill('Change default');
  await page.getByRole('button', { name: 'Send' }).click();
  const proposal = page.locator('.proposal');
  await proposal.getByText('Preview changes').click();
  await expect(proposal.getByText(/Quick/)).toBeVisible();
  await expect(proposal.locator('pre')).not.toContainText('"roles"');
  await proposal.getByRole('button', { name: 'Apply' }).click();
  await proposal.getByRole('button', { name: 'Undo' }).click();
  await expect(proposal.getByText('reverted')).toBeVisible();
});
