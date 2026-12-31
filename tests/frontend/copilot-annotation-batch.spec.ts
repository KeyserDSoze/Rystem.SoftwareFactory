import { expect, test } from '@playwright/test';

test('Copilot previews every batch status change and supports undo', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'CodeReady',
    platforms: ['dotnet'], features: [], artifacts: [{ path: 'src/Stock.cs', content: 'class Stock { }' }] }, revision: 3 };
  let status = 'pending', sent = false;
  const session = { id: 'session', updatedAt: '2026-01-01T00:00:00Z', messages: [
    { role: 'user', text: 'Handle design comments', tools: [] },
    { role: 'assistant', text: 'Review the changes', tools: ['propose_annotation_statuses'], proposalId: 'proposal' }
  ] };
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/copilot/turn') { sent = true; result = { value: session, revision: 1 }; }
    else if (path === '/copilot/sessions') result = sent ? [session] : [];
    else if (path === '/projects/' + id + '/annotation-proposals') result = sent ? [{
      id: 'proposal', projectId: id, status, action: 'batch-status', body: '',
      anchor: { path: 'src/Stock.cs', start: 6, quote: 'Stock', contentHash: 'hash' },
      changes: ['Stock', 'class'].map((quote, i) => ({ threadId: 'thread-' + i, tag: 'design', before: 'open', after: 'handled',
        anchor: { path: 'src/Stock.cs', start: i, quote, contentHash: 'hash' } }))
    }] : [];
    else if (path === '/copilot/annotation-proposals/proposal/decide') {
      status = route.request().postDataJSON().undo ? 'reverted' : 'applied'; result = { status };
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByRole('textbox', { name: 'Copilot message' }).fill('Handle design comments');
  await page.getByRole('button', { name: 'Send' }).click();
  const proposal = page.locator('.proposal');
  await expect(proposal.getByText('open → handled')).toHaveCount(2);
  await proposal.getByRole('button', { name: 'Apply' }).click();
  await proposal.getByRole('button', { name: 'Undo' }).click();
  await expect(proposal.getByText('reverted')).toBeVisible();
});
