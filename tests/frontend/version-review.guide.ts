import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { current, historical, diff, proposal, id } from './version-review.fixture.ts';

for (const language of ['en', 'it']) {
  test('capture version review ' + language, async ({ page }, testInfo) => {
    const dir = resolve(testInfo.config.rootDir, '../../guides/images'); mkdirSync(dir, { recursive: true });
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [{ value: current, revision: 3 }];
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path.endsWith('/autopilot')) body = null;
      else if (path.endsWith('/versions')) body = [{ revision: 2, stage: 'RedVerified', savedAt: '2026-01-01T10:00:00Z' }];
      else if (path.endsWith('/versions/2')) body = { project: historical };
      else if (path.endsWith('/version-comparison')) body = diff;
      else if (path.endsWith('/version-comparison/regenerate')) body = proposal;
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    await page.getByLabel('Project version').selectOption('2');
    const panel = page.locator('.job').filter({ has: page.getByRole('heading', { name: language === 'it' ? 'Confronto assistito delle versioni' : 'Assisted version review' }) });
    await panel.getByLabel(language === 'it' ? 'File per il confronto AI' : 'File for AI review').selectOption('src/Stock.cs');
    await panel.getByLabel(language === 'it' ? 'Istruzioni per il confronto' : 'Review instructions').fill(
      language === 'it' ? 'Confronta il comportamento del file' : 'Compare file behavior');
    await panel.getByRole('button', { name: language === 'it' ? 'Proponi rigenerazione file' : 'Propose file regeneration' }).click();
    await expect(panel.getByRole('button', { name: language === 'it' ? 'Applica' : 'Apply', exact: true })).toBeVisible();
    await panel.screenshot({ path: resolve(dir, 'version-review-' + language + '.png') });
  });
}
