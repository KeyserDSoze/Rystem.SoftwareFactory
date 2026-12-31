import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture source assessment ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
      platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
    const note = { id: 'note', topic: 'Units', finding: language === 'it' ? 'Usare unità intere' : 'Use integer units',
      status: 'pending', sources: [{ url: 'https://example.com/spec', evidence: 'Integer units' },
        { url: 'https://other.example/spec', evidence: 'Units' }] };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/projects/' + id + '/research') body = [{ value: note, revision: 1 }];
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    await page.getByText(language === 'it' ? 'Ricerca e fonti' : 'Research and sources', { exact: false }).first().click();
    const card = page.locator('details.job').filter({ has: page.getByText(language === 'it' ? 'Valutazione attendibilità fonte' : 'Source reliability assessment', { exact: true }) }).first();
    await card.locator('summary').click();
    await card.getByLabel(language === 'it' ? 'Giudizio complessivo' : 'Overall verdict').selectOption('reliable');
    await card.getByLabel(language === 'it' ? 'Autorevolezza' : 'Authority').selectOption('strong');
    await card.getByLabel(language === 'it' ? 'Pertinenza' : 'Relevance').selectOption('strong');
    await card.getByLabel(language === 'it' ? 'Attualità' : 'Currency').selectOption('uncertain');
    await card.getByLabel(language === 'it' ? 'Riscontro' : 'Corroboration').selectOption('strong');
    await card.getByLabel(language === 'it' ? 'Fonte 2' : 'Source 2').check();
    await card.getByLabel(language === 'it' ? 'Motivo della valutazione' : 'Assessment reason').fill(
      language === 'it' ? 'Specifica aggiornata, confrontata con la seconda fonte.' : 'Maintained specification, compared with the second source.');
    await expect(card.getByRole('button', { name: language === 'it' ? 'Salva valutazione' : 'Save assessment' })).toBeEnabled();
    await card.screenshot({ path: resolve(dir, 'research-assessment-' + language + '.png') });
  });
}
