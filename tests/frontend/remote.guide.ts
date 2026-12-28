import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture remote verification ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images');
    mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Reviewed',
      platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: 'Reviewed' }, revision: 1 };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/projects') body = [project];
      else if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/api/workers') body = [{ id: 'pc', name: 'Build PC', capabilities: ['dotnet', 'react'], enabled: true }];
      else if (path.endsWith('/jobs')) body = [{ id: 'job', phase: 'green', status: 'succeeded', workerId: 'pc',
        summary: 'xUnit: 2 executed, 0 failed.', report: { archiveSha256: 'a'.repeat(64),
          checks: [{ name: 'Stock [flow:stock-list]', status: 'passed', platform: 'dotnet' }],
          flowCoverage: [{ flowId: 'stock-list', checks: ['Stock [flow:stock-list]'] }] } }];
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: language === 'en' ? 'Settings' : 'Impostazioni' }).click();
    const card = page.getByRole('heading', { name: language === 'en' ? 'Verification PCs' : 'PC di verifica' }).locator('..');
    await expect(card).toBeVisible();
    await card.screenshot({ path: resolve(dir, 'workers-' + language + '.png') });
    await page.getByRole('button', { name: language === 'en' ? 'Quality & tests' : 'Qualità e test' }).click();
    await page.getByRole('combobox').last().selectOption(id);
    await page.getByText(language === 'en' ? 'Individual test results' : 'Risultati dei singoli test', { exact: false }).click();
    await expect(page.getByText('stock-list', { exact: false }).first()).toBeVisible();
    await page.locator('.content').screenshot({ path: resolve(dir, 'quality-' + language + '.png') });
  });
}
