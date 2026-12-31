import { expect, test } from '@playwright/test';

test('Review selection, reply, resolve and reopen an artifact', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const path = 'src/Stock.cs', content = 'class Stock { }';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'CodeReady',
    platforms: ['dotnet'], features: [], artifacts: [{ path, content }], red: null, green: null, review: null }, revision: 3 };
  let thread: { value: { id: string; projectId: string; anchor: object; resolved: boolean; status?: string; outdated: boolean;
    messages: { author: string; body: string; at: string }[] }; revision: number } | null = null;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const url = new URL(route.request().url()), p = url.pathname.replace('/api', '');
    let result: unknown = [];
    if (p === '/projects') result = [project];
    else if (p === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (p === '/projects/' + id + '/annotations') {
      if (route.request().method() === 'POST') {
        const body = route.request().postDataJSON();
        expect(body).toMatchObject({ projectRevision: 3, path, start: 6, quote: 'Stock', body: 'Check invariants' });
        thread = { revision: 1, value: { id: 'thread', projectId: id, anchor: { path, start: 6, quote: 'Stock', contentHash: 'hash' },
          resolved: false, outdated: false, messages: [{ author: 'User', body: body.body, at: '2026-01-01T00:00:00Z' }] } };
        result = thread;
      } else result = thread ? [thread] : [];
    } else if (p.endsWith('/thread/reply') && thread) {
      const body = route.request().postDataJSON(); thread.value.messages.push({ author: 'User', body: body.body, at: '2026-01-01T00:00:00Z' });
      thread.revision++; thread.value.resolved = false; result = thread;
    } else if (p.endsWith('/thread/status') && thread) {
      thread.value.status = route.request().postDataJSON().status; thread.revision++; result = thread;
    } else if (p.endsWith('/thread/resolve') && thread) {
      thread.value.resolved = route.request().postDataJSON().resolved;
      thread.value.status = thread.value.resolved ? 'handled' : 'open'; thread.revision++; result = thread;
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.locator('select').filter({ has: page.locator('option', { hasText: path }) }).selectOption(path);
  const source = page.getByLabel('Artifact text');
  await source.evaluate((el: HTMLTextAreaElement) => { el.focus(); el.setSelectionRange(6, 11); });
  await page.getByRole('button', { name: 'Annotate selection' }).click();
  await page.getByLabel('Review comment').fill('Check invariants');
  await page.getByRole('button', { name: 'Add comment' }).click();
  await expect(page.getByText('Check invariants')).toBeVisible();
  await page.getByLabel('Reply', { exact: true }).fill('Done');
  await page.getByRole('button', { name: 'Send reply' }).click();
  await expect(page.getByText('Done', { exact: false })).toBeVisible();
  await page.getByLabel('Thread status').selectOption('later');
  await expect(page.getByLabel('Thread status')).toHaveValue('later');
  await page.getByRole('button', { name: 'Resolve', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Reopen' })).toBeVisible();
  await page.getByRole('button', { name: 'Reopen' }).click();
  await expect(page.getByRole('button', { name: 'Resolve', exact: true })).toBeVisible();
});
