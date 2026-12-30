import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture round choices ' + language, async ({ page }, testInfo) => {
    const dir = resolve(testInfo.config.rootDir, '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
      platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/projects') body = [project];
      else if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/api/projects/' + id + '/autopilot') body = null;
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    const mode = page.getByLabel(language === 'it' ? 'Scelte utente' : 'User choices').first();
    await expect(mode).toBeVisible();
    await mode.selectOption('loop');
    await mode.locator('..').screenshot({ path: resolve(dir, 'round-choices-' + language + '.png') });
  });
}
