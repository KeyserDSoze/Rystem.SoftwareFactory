import { expect, test } from '@playwright/test';

test('Filter project threads and update matching statuses together', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'CodeReady',
    platforms: ['dotnet'], features: [], artifacts: [{ path: 'src/Stock.cs', content: 'class Stock { }' }] }, revision: 3 };
  const threads = ['one', 'two'].map((key, index) => ({ revision: 1, value: {
    id: key, projectId: id, tag: 'design', status: 'open', resolved: false, outdated: false,
    anchor: { path: 'src/Stock.cs', start: 6, quote: 'Stock', contentHash: 'hash' },
    messages: [{ author: 'User', body: 'Review ' + (index + 1), at: '2026-01-01T00:00:00Z' }]
  } }));
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const url = new URL(route.request().url()), path = url.pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/projects/' + id + '/annotations/search') {
      const tag = url.searchParams.get('tag');
      const items = threads.filter(t => !tag || t.value.tag === tag);
      result = { items, total: items.length, nextOffset: null, statusCounts: {} };
    } else if (path === '/projects/' + id + '/annotations/status-batch') {
      const changes = route.request().postDataJSON().changes;
      expect(changes).toHaveLength(2);
      for (const change of changes) {
        const thread = threads.find(t => t.value.id === change.id)!;
        expect(change.revision).toBe(thread.revision);
        thread.value.status = change.status; thread.revision++;
      }
      result = threads;
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('Project review threads').click();
  await page.getByLabel('Tag filter').fill('design');
  await page.getByRole('button', { name: 'Filter threads' }).click();
  await expect(page.getByText('Review 1')).toBeVisible();
  await page.getByRole('button', { name: 'Select all matching' }).click();
  await page.getByRole('button', { name: 'Update selected' }).click();
  await expect(page.getByText('design · Handled')).toHaveCount(2);
});
