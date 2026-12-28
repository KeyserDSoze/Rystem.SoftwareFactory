import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture software roles ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [
        { id: 'brainstormer', instructions: 'Explore alternatives.', task: 'brainstorm' },
        { id: 'project-manager', instructions: 'Decide whether work proceeds.', task: 'review', includeInDefaultSquads: false }
      ] }, revision: 1 };
      else if (path === '/team/roles/catalog') body = [
        { id: 'business-analyst', nameEn: 'Business analyst', nameIt: 'Analista funzionale', areaEn: 'Requirements', areaIt: 'Requisiti', task: 'analysis', instructions: 'Model business rules.' },
        { id: 'architect', nameEn: 'Software architect', nameIt: 'Architetto software', areaEn: 'Architecture', areaIt: 'Architettura', task: 'analysis', instructions: 'Define DDD boundaries.' },
        { id: 'qa-engineer', nameEn: 'QA engineer', nameIt: 'Ingegnere QA', areaEn: 'Quality', areaIt: 'Qualità', task: 'test-design', instructions: 'Design tests.' }
      ];
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: language === 'en' ? 'AI teams' : 'Squadre AI' }).click();
    const card = page.getByRole('heading', { name: language === 'en' ? 'Software role catalog' : 'Catalogo dei ruoli software' }).locator('../..');
    await expect(card.getByRole('option', { name: language === 'en' ? /Software architect/ : /Architetto software/ })).toHaveCount(1);
    await card.getByLabel(language === 'en' ? 'Catalog role' : 'Ruolo dal catalogo').selectOption('architect');
    await card.screenshot({ path: resolve(dir, 'team-catalog-' + language + '.png') });
  });
}
