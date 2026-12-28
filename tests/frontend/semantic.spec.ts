import { expect, test } from '@playwright/test';

const id = '11111111-1111-4111-8111-111111111111';
test('Semantic indexing needs confirmation and exposes search results', async ({ page }) => {
  let built = false;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let body: unknown = [];
    if (path === '/projects') body = [{ value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null,
      stage: 'CodeReady', platforms: ['dotnet'], features: [], artifacts: [] }, revision: 3 }];
    else if (path === '/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [], embeddingIntegrationId: 'embed' }, revision: 1 };
    else if (path.endsWith('/autopilot')) body = null;
    else if (path.endsWith('/semantic')) body = { exists: false, fresh: false, chunks: 0 };
    else if (path.endsWith('/semantic/build')) {
      expect(route.request().postDataJSON()).toEqual({ revision: 3 }); built = true;
      body = { exists: true, fresh: true, chunks: 2, truncated: false };
    } else if (path.endsWith('/semantic/search')) {
      expect(route.request().postDataJSON()).toEqual({ query: 'stock', includeSuite: false });
      body = { hits: [{ projectId: id, path: 'src/Stock.cs', offset: 0, snippet: 'stock', score: 0.9 }], missingOrStale: [] };
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/'); await page.getByRole('button', { name: /Inventory/ }).click();
  page.once('dialog', d => void d.accept());
  await page.getByRole('button', { name: 'Build index' }).click();
  await expect.poll(() => built).toBe(true);
  await page.getByLabel('Search query').fill('stock');
  await page.getByRole('button', { name: 'Search', exact: true }).click();
  await expect(page.getByText('src/Stock.cs')).toBeVisible();
});
