import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { preview, candidate } from './ai-history-retention.fixture.ts';

for (const language of ['en', 'it']) {
  test('Capture AI history retention ' + language, async ({ page }, testInfo) => {
    const dir = resolve(testInfo.config.rootDir, '../../guides/images'); mkdirSync(dir, { recursive: true });
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      const body = path === '/api/settings' ? { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 }
        : path === '/api/ai/retention/preview' ? preview : [];
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: language === 'it' ? 'Impostazioni' : 'Settings' }).click();
    await page.getByText(language === 'it' ? 'Conservazione cronologia AI' : 'AI history retention', { exact: true }).click();
    await page.getByRole('button', { name: language === 'it' ? 'Anteprima record eliminabili' : 'Preview eligible records' }).click();
    const panel = page.locator('details.job').filter({ has: page.getByText(language === 'it' ? 'Conservazione cronologia AI' : 'AI history retention', { exact: true }) });
    await expect(panel.getByRole('checkbox', { name: new RegExp(candidate.id) })).toBeVisible();
    await panel.screenshot({ path: resolve(dir, 'ai-history-retention-' + language + '.png') });
  });
}
