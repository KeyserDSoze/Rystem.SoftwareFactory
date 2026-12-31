import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture AI routing tool setting ' + language, async ({ page }, testInfo) => {
    const dir = resolve(testInfo.config.rootDir, '../../guides/images'); mkdirSync(dir, { recursive: true });
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/api/copilot/tools') body = [{ id: 'ai_routing', scope: 'settings',
        description: 'Read AI task routes, active role overrides and safe integration metadata. Filter by task or integrationId. Page integrations with offset and role overrides with roleOffset. Use before proposing routes.', proposes: false }];
      else if (path === '/api/copilot/preferences') body = { value: { disabled: [] }, revision: 1 };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: language === 'it' ? 'Impostazioni' : 'Settings' }).click();
    const panel = page.locator('section').filter({ has: page.getByRole('heading', { name: language === 'it' ? 'Copilot · Strumenti' : 'Copilot · Tools' }) });
    await expect(panel.getByRole('checkbox', { name: /ai_routing/ })).toBeChecked();
    await panel.screenshot({ path: resolve(dir, 'copilot-ai-routing-' + language + '.png') });
  });
}
