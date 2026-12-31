import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture artifact review ' + language, async ({ page }, testInfo) => {
    const dir = resolve(testInfo.config.rootDir, '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
      platforms: ['dotnet'], features: [], artifacts: [{ path: 'src/Stock.cs', content: 'class Stock { }' }], red: null, green: null, review: null }, revision: 1 };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/projects') body = [project];
      else if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/api/projects/' + id + '/annotations') body = [{ revision: 1, value: {
        id: 'thread', projectId: id, anchor: { path: 'src/Stock.cs', start: 6, quote: 'Stock', contentHash: 'hash' },
        resolved: false, status: 'open', outdated: false, messages: [{ author: 'User', body: language === 'it' ? 'Verificare gli invarianti' : 'Check invariants', at: '2026-01-01T00:00:00Z' }]
      } }];
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    await page.locator('select').filter({ has: page.locator('option', { hasText: 'src/Stock.cs' }) }).selectOption('src/Stock.cs');
    const review = page.locator('.artifact-review');
    await expect(review.getByText(language === 'it' ? 'Verificare gli invarianti' : 'Check invariants')).toBeVisible();
    await review.screenshot({ path: resolve(dir, 'artifact-review-' + language + '.png') });
  });
}
