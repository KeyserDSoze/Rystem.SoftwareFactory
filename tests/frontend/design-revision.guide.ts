import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture design revision ' + language, async ({ page }) => {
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
    const summary = page.getByText(language === 'it' ? 'Rifinisci o riscrivi il disegno' : 'Refine or rewrite design');
    await expect(summary).toBeVisible();
    await summary.click();
    await page.getByLabel(language === 'it' ? 'Obiettivo della revisione' : 'Revision objective').fill(
      language === 'it' ? 'Chiarire i limiti di inventario' : 'Clarify inventory limits');
    await summary.locator('..').screenshot({ path: resolve(dir, 'design-revision-' + language + '.png') });
  });
}
