import { test, expect } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture workspace ' + language, async ({ page }) => {
    const directory = resolve(process.cwd(), '../../guides/images');
    mkdirSync(directory, { recursive: true });
    await page.addInitScript(lang => localStorage.setItem('factory-language', lang), language);
    await page.goto('/');
    await expect(page.getByRole('heading', { name: 'Software Factory' })).toBeVisible();
    await page.screenshot({ path: resolve(directory, 'projects-' + language + '.png') });
    await page.getByRole('button', { name: language === 'en' ? 'Settings' : 'Impostazioni' }).click();
    await page.screenshot({ path: resolve(directory, 'settings-' + language + '.png'), fullPage: true });
    await page.getByRole('button', { name: language === 'en' ? 'AI teams' : 'Squadre AI' }).click();
    await page.screenshot({ path: resolve(directory, 'teams-' + language + '.png'), fullPage: true });
    await page.getByRole('button', { name: 'Copilot', exact: true }).click();
    await page.screenshot({ path: resolve(directory, 'copilot-' + language + '.png'), fullPage: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
      platforms: ['dotnet', 'react'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
    const run = { revision: 4, value: { id: 'run', kind: 'design', featureId: null, phase: 'awaiting-approval',
      round: 1, calls: 4, lineup: { creator: { id: 'analyst' }, reviewers: [{ id: 'reviewer' }], director: { id: 'director' } },
      ideas: [], versions: [{ round: 1, candidate: '{"features":[]}', reviews: [], decision: { verdict: 'approve', score: 8 } }] } };
    await page.addInitScript(() => sessionStorage.setItem('factory-token', 'guide-token'));
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/projects/' + id + '/editorial') body = [run];
      else if (path.endsWith('/autopilot')) body = null;
      await route.fulfill({ json: body });
    });
    await page.reload();
    await page.getByRole('button', { name: /Inventory/ }).click();
    await expect(page.locator('.editorial-panel').getByRole('button', { name: language === 'en' ? 'Apply candidate' : 'Applica proposta' })).toBeVisible();
    await page.locator('.editorial-panel').screenshot({ path: resolve(directory, 'editorial-' + language + '.png') });
  });
}
