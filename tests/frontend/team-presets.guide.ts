import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture project team presets ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
      platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
    const settings = { language, integrations: [], routes: {}, roles: [], projectTeamPresets: [
      { id: 'standard', name: 'Standard', kind: 'design', baseId: null, overrides: {} },
      { id: 'focused', name: 'Focused design', kind: 'design', baseId: 'standard', overrides: { maxRounds: 1 } },
      { id: 'quality', name: 'Quality checks', kind: 'tests', baseId: null, overrides: {} }
    ], projectTeamDefaults: { design: 'standard' } };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/settings') body = { value: settings, revision: 1 };
      else if (path.endsWith('/autopilot')) body = null;
      else if (path.endsWith('/team')) body = { value: { presetIds: { design: 'focused' } }, revision: 1 };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    await page.getByText(language === 'en' ? 'Project team presets' : 'Preset delle squadre del progetto').click();
    const card = page.locator('details.team-card').filter({ hasText: language === 'en' ? 'Project team presets' : 'Preset delle squadre del progetto' });
    await expect(card.getByRole('option', { name: 'Focused design' })).toHaveCount(1);
    await card.screenshot({ path: resolve(dir, 'team-presets-' + language + '.png') });
  });
}
