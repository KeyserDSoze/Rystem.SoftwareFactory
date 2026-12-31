import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { id, project, session, proposal } from './copilot-version-review.fixture.ts';

for (const language of ['en', 'it']) {
  test('Capture Copilot regeneration ' + language, async ({ page }, testInfo) => {
    const dir = resolve(testInfo.config.rootDir, '../../guides/images'); mkdirSync(dir, { recursive: true });
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/copilot/sessions') body = [session];
      else if (path === '/projects/' + id + '/proposals') body = [proposal];
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    await page.getByRole('button', { name: 'Copilot', exact: true }).click();
    const panel = page.locator('.proposal');
    await expect(panel.getByRole('button', { name: language === 'it' ? 'Applica' : 'Apply' })).toBeVisible();
    await panel.getByText(language === 'it' ? 'Anteprima modifiche' : 'Preview changes').click();
    await panel.screenshot({ path: resolve(dir, 'copilot-version-review-' + language + '.png') });
  });
}
