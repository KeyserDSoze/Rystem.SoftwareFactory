import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture design merge ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111', fork = '22222222-2222-4222-8222-222222222222';
    const feature = { id: 'stock', name: 'Stock', description: 'Track stock', children: [] };
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
      platforms: ['dotnet'], features: [feature], artifacts: [], red: null, green: null, review: null }, revision: 3 };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path.endsWith('/autopilot')) body = null;
      else if (path.endsWith('/design/forks')) body = [{ id: fork, name: 'Stock alternative', revision: 2, baseRevision: 2 }];
      else if (path.endsWith('/design/merge/preview')) body = { targetRevision: 3, sourceId: fork, sourceRevision: 2,
        orderConflict: false, oursOrder: ['stock'], theirsOrder: ['stock'],
        changes: [{ id: 'stock', base: feature, ours: { ...feature, name: 'Local' },
          theirs: { ...feature, name: 'Incoming' }, merged: null, conflict: true }] };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    await page.getByText(language === 'en' ? 'Design forks and merge' : 'Rami e merge del disegno').click();
    await page.getByRole('button', { name: language === 'en' ? 'Preview design merge' : 'Anteprima merge del disegno' }).click();
    const card = page.getByText(language === 'en' ? 'Design forks and merge' : 'Rami e merge del disegno').locator('../..');
    await expect(card.getByRole('button', { name: 'theirs', exact: true })).toBeVisible();
    await card.screenshot({ path: resolve(dir, 'design-merge-' + language + '.png') });
  });
}
