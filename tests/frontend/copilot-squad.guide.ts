import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture Copilot streaming ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang);
      sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/api/copilot/stream-available') body = true;
      else if (path.startsWith('/api/copilot/pages/')) body = { suggestionsEn: [], suggestionsIt: [] };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: 'Copilot', exact: true }).click();
    const toggle = page.getByLabel(language === 'en' ? 'Stream replies' : 'Risposte in streaming');
    await expect(toggle).toBeVisible();
    await toggle.check();
    await page.locator('.copilot-panel').screenshot({ path: resolve(dir, 'copilot-squad-' + language + '.png') });
  });
}
