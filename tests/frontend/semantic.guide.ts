import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture semantic search ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'CodeReady',
      platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 3 };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [], embeddingIntegrationId: 'embedding' }, revision: 1 };
      else if (path.endsWith('/autopilot')) body = null;
      else if (path.endsWith('/semantic')) body = { exists: true, fresh: true, chunks: 12, truncated: false };
      else if (path.endsWith('/semantic/search')) body = { hits: [{ projectId: id, path: 'src/Inventory/Stock.cs', offset: 0,
        snippet: 'public sealed class Stock', score: 0.91 }], missingOrStale: [] };
      await route.fulfill({ json: body });
    });
    await page.goto('/'); await page.getByRole('button', { name: /Inventory/ }).click();
    const card = page.locator('.ui-card.panel').filter({ has: page.getByRole('heading', {
      name: language === 'en' ? 'Semantic code search' : 'Ricerca semantica del codice' }) });
    await card.getByLabel(language === 'en' ? 'Search query' : 'Cerca').fill('stock');
    await card.getByRole('button', { name: language === 'en' ? 'Search' : 'Cerca', exact: true }).click();
    await expect(card.getByText('src/Inventory/Stock.cs', { exact: false })).toBeVisible();
    await card.screenshot({ path: resolve(dir, 'semantic-' + language + '.png') });
  });
}
