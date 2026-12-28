import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture project merge ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images');
    mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const fork = '22222222-2222-4222-8222-222222222222';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'CodeReady',
      platforms: ['dotnet'], features: [], artifacts: [], red: { passed: false }, green: null, review: null }, revision: 3 };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path.endsWith('/autopilot')) body = null;
      else if (path.endsWith('/forks')) body = [{ id: fork, name: 'Candidate', revision: 2, baseRevision: 1 }];
      else if (path.endsWith('/merge/preview')) body = { targetRevision: 3, sourceId: fork, sourceRevision: 2,
        files: [{ path: 'src/Stock.cs', base: 'return 1;', ours: 'return 2;', theirs: 'return 3;', merged: null, conflict: true }] };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    await page.getByText(language === 'en' ? 'Project forks and merge' : 'Rami di progetto e merge').click();
    await page.getByRole('button', { name: language === 'en' ? 'Preview merge' : 'Anteprima merge' }).click();
    await page.getByRole('button', { name: 'theirs', exact: true }).click();
    const card = page.getByText(language === 'en' ? 'Project forks and merge' : 'Rami di progetto e merge').locator('../..');
    await expect(card).toBeVisible();
    await card.screenshot({ path: resolve(dir, 'merge-' + language + '.png') });
  });
}
