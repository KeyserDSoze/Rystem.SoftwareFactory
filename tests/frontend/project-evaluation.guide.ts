import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture project evaluation ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
      platforms: ['dotnet'], features: [{ id: 'stock', name: 'Stock', description: 'Manage stock', children: [] }],
      artifacts: [], red: null, green: null, review: null }, revision: 1 };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/projects/' + id) body = project;
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [], squads: [] }, revision: 1 };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    const section = page.locator('.work-panel details').filter({ has: page.getByText(language === 'it' ? 'Valuta il lavoro esistente' : 'Evaluate existing work', { exact: true }) }).first();
    await section.locator('summary').click();
    await expect(section.getByRole('button', { name: language === 'it' ? 'Avvia valutazione' : 'Start evaluation' })).toBeVisible();
    await section.screenshot({ path: resolve(dir, 'project-evaluation-' + language + '.png') });
  });
}
