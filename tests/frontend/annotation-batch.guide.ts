import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('Capture project review filters ' + language, async ({ page }, testInfo) => {
    const dir = resolve(testInfo.config.rootDir, '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'CodeReady',
      platforms: ['dotnet'], features: [], artifacts: [{ path: 'src/Stock.cs', content: 'class Stock { }' }] }, revision: 3 };
    const items = ['Design', 'Naming'].map((tag, index) => ({ revision: 1, value: {
      id: 'thread-' + index, projectId: id, tag, status: 'open', resolved: false, outdated: false,
      anchor: { path: 'src/Stock.cs', start: 6, quote: 'Stock', contentHash: 'hash' },
      messages: [{ author: 'User', body: language === 'it' ? 'Verificare il modello' : 'Review the model', at: '2026-01-01T00:00:00Z' }]
    } }));
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/projects') body = [project];
      else if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/api/projects/' + id + '/annotations/search') body = { items, total: 2, nextOffset: null, statusCounts: {} };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    await page.getByText(language === 'it' ? 'Discussioni di revisione del progetto' : 'Project review threads').click();
    await page.getByRole('button', { name: language === 'it' ? 'Seleziona tutti i risultati' : 'Select all matching' }).click();
    const browser = page.locator('.annotation-browser');
    await expect(browser.getByText(/2 \/ 100/)).toBeVisible();
    await browser.screenshot({ path: resolve(dir, 'annotation-batch-' + language + '.png') });
  });
}
