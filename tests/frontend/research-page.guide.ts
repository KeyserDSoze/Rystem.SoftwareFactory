import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture source page preview ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
      platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/projects') body = [project];
      else if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path.endsWith('/autopilot')) body = null;
      else if (path.endsWith('/research/read-page')) body = { url: 'https://docs.example.com/page',
        evidence: language === 'en' ? 'Stock is counted in whole units.' : 'Le scorte sono conteggiate in unità intere.' };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    await page.getByText(language === 'en' ? 'Research and sources' : 'Ricerca e fonti').click();
    const card = page.getByText(language === 'en' ? 'Read a source page' : 'Leggi una pagina fonte', { exact: true }).locator('..');
    await card.getByLabel('HTTPS URL').fill('https://docs.example.com/page');
    await card.getByRole('button', { name: language === 'en' ? 'Read URL' : 'Leggi URL' }).click();
    await expect(card.getByRole('button', { name: language === 'en' ? 'Use page text' : 'Usa testo pagina' })).toBeVisible();
    await card.screenshot({ path: resolve(dir, 'research-page-' + language + '.png') });
  });
}
