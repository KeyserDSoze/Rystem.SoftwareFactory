import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture projectManager research ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
      platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
    const run = { revision: 4, value: { id: 'run', kind: 'design', featureId: null, phase: 'awaiting-research',
      round: 1, calls: 5, lineup: { creator: { id: 'analyst' }, reviewers: [{ id: 'reviewer' }], projectManager: { id: 'projectManager' } },
      ideas: [], versions: [], research: [{ request: { query: 'stock units', reason: 'Confirm units' }, noteId: null, outcome: 'pending' }] } };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path.endsWith('/autopilot')) body = null;
      else if (path === '/projects/' + id + '/work') body = [run];
      else if (path.endsWith('/research/search-providers')) body = ['brave', 'tavily'];
      else if (path.endsWith('/research/search')) body = [{ url: 'https://example.com/spec', evidence: 'Stock uses integer units.' }];
      else if (path.endsWith('/research/check-source')) body = { result: 'matched' };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    const card = page.getByRole('heading', { name: language === 'en' ? 'Project manager research request' : 'Richiesta di ricerca del capo progetto' }).locator('..');
    await expect(card).toBeVisible();
    await card.getByRole('button', { name: language === 'en' ? 'Send search' : 'Invia ricerca' }).click();
    await card.getByRole('button', { name: language === 'en' ? 'Use source' : 'Usa fonte' }).click();
    await card.getByRole('button', { name: language === 'en' ? 'Check source text' : 'Verifica testo fonte' }).click();
    await expect(card.getByText(language === 'en' ? 'Text found. It will be checked again on approval.' : 'Testo trovato. Sarà ricontrollato all’approvazione.')).toBeVisible();
    await card.screenshot({ path: resolve(dir, 'research-' + language + '.png') });
  });
}
