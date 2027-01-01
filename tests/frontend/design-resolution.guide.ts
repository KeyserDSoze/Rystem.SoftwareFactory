import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { id, project, source } from './design-resolution.fixture.ts';

for (const language of ['en', 'it']) {
  test('capture design findings ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/projects/' + id) body = project;
      else if (path === '/projects/' + id + '/work') body = [source];
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    const panel = page.getByTestId('design-findings');
    await expect(panel).toBeVisible();
    await panel.getByRole('checkbox').first().check();
    await panel.screenshot({ path: resolve(dir, 'design-resolution-' + language + '.png') });
  });
}
