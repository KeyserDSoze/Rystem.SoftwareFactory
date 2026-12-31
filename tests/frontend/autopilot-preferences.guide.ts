import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture autopilot preferences ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
      platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
    const options = { maxRepairs: 2, maxAiCalls: 50, autoApproveDesign: false, autoApproveScaffold: true,
      autoApplyTeamWork: true, choiceMode: 'before-apply' };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname.replace('/api', '');
      let body: unknown = [];
      if (path === '/projects') body = [project];
      else if (path === '/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path.endsWith('/autopilot')) body = null;
      else if (path.endsWith('/autopilot/preferences')) body = { value: options, revision: 1 };
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    const card = page.getByRole('heading', { name: language === 'it' ? 'Flusso di lavoro' : 'Workflow', exact: true }).locator('../..');
    await expect(card.getByRole('button', { name: language === 'it' ? 'Salva preferenze Autopilot' : 'Save autopilot defaults' })).toBeVisible();
    await expect(card.getByLabel(language === 'it' ? 'Limite chiamate AI' : 'AI call limit')).toHaveValue('50');
    await card.screenshot({ path: resolve(dir, 'autopilot-preferences-' + language + '.png') });
  });
}
