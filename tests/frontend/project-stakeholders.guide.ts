import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture Copilot stakeholder proposal ' + language, async ({ page }, testInfo) => {
    const dir = resolve(testInfo.config.rootDir, '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
      platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
    const session = { id: 'session', updatedAt: '2026-01-01T00:00:00Z', messages: [
      { role: 'user', text: language === 'it' ? 'Aggiorna gli stakeholder' : 'Update stakeholders', tools: [] },
      { role: 'assistant', text: language === 'it' ? 'Controlla la proposta.' : 'Review the proposal.',
        tools: ['propose_stakeholders'], proposalId: 'proposal' }
    ] };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/projects') body = [project];
      else if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/api/copilot/sessions') body = [session];
      else if (path === '/api/projects/' + id + '/stakeholder-proposals') body = [{ id: 'proposal', projectId: id,
        status: 'pending', baseRevision: 1, before: { personas: [] },
        after: { personas: [{ id: 'operator', name: language === 'it' ? 'Operatore' : 'Operator',
          role: language === 'it' ? 'Addetto al magazzino' : 'Warehouse staff',
          goals: [language === 'it' ? 'Contare le scorte' : 'Count stock'], constraints: [] }] } }];
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    await page.getByRole('button', { name: 'Copilot', exact: true }).click();
    const proposal = page.locator('.proposal');
    await expect(proposal).toBeVisible();
    await proposal.getByText(language === 'it' ? 'Anteprima modifiche' : 'Preview changes').click();
    await expect(proposal.getByText(/magazzino|Warehouse staff/)).toBeVisible();
    await proposal.screenshot({ path: resolve(dir, 'project-stakeholders-' + language + '.png') });
  });
}
