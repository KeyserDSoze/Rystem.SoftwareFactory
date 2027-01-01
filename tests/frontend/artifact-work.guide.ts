import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { id, projectFor } from './artifact-work.fixture.ts';

for (const language of ['en', 'it']) {
  test('capture artifact work ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const project = projectFor('tests');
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
    const summary = page.getByText(language === 'it' ? 'Lavora sui file selezionati' : 'Work on selected files');
    await expect(summary).toBeVisible();
    await summary.click();
    await page.getByLabel(language === 'it' ? 'Modalità di lavoro' : 'Work mode').selectOption('refine');
    await page.getByRole('checkbox', { name: 'tests/Stock.cs', exact: true }).check();
    await page.getByLabel(language === 'it' ? 'Obiettivo revisione file' : 'File revision objective')
      .fill(language === 'it' ? 'Chiarire il comportamento' : 'Clarify behavior');
    await summary.locator('..').screenshot({ path: resolve(dir, 'artifact-work-' + language + '.png') });
  });
}
