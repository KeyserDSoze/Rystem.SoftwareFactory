import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture Copilot settings questions ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const suggestion = language === 'it' ? 'Riassumi i costi AI di questo mese' : 'Summarize AI costs this month';
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/api/copilot/pages/settings') body = {
        suggestionsEn: ['Summarize AI costs this month'], suggestionsIt: ['Riassumi i costi AI di questo mese']
      };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: language === 'it' ? 'Impostazioni' : 'Settings' }).click();
    await page.getByRole('button', { name: 'Copilot', exact: true }).click();
    await expect(page.getByRole('button', { name: suggestion })).toBeVisible();
    await page.locator('.copilot-panel').screenshot({ path: resolve(dir, 'copilot-settings-insights-' + language + '.png') });
  });
}
