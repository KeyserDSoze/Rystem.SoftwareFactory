import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture project choices ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
      platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/projects') body = [project];
      else if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/api/projects/' + id + '/autopilot') body = { status: 'waiting', repairs: 0, maxRepairs: 1 };
      else if (path === '/api/projects/' + id + '/work') body = [{ revision: 8, value: { id: 'run', kind: 'design',
        featureId: null, phase: 'awaiting-choice', choiceMode: 'before-apply', round: 1, calls: 5,
        lineup: { creator: { id: 'analyst' }, reviewers: [], projectManager: { id: 'manager' } }, ideas: [],
        versions: [{ round: 1, candidate: '{"features":[]}', reviews: [], decision: { verdict: 'approve', score: 9,
          choices: [{ question: language === 'it' ? 'Quale archivio?' : 'Which storage?', alternatives: ['PostgreSQL', 'SQLite'], recommended: 0 }] } }] } }];
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    const card = page.locator('.job').filter({ has: page.getByRole('heading', { name: language === 'it' ? 'Scelte da confermare' : 'Project choices' }) });
    await expect(card).toBeVisible();
    await card.screenshot({ path: resolve(dir, 'project-choices-' + language + '.png') });
  });
}
