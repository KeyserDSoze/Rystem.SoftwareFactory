import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture project checkpoints ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const id = '11111111-1111-4111-8111-111111111111';
    const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null,
      stage: 'DesignReady', platforms: ['dotnet', 'react'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/projects') body = [project];
      else if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      else if (path === '/api/projects/' + id + '/checkpoints') body = [
        { projectRevision: 1, task: 'analysis', roleId: 'functional-analyst', round: 1, completedAt: '2026-12-01T10:00:00Z',
          source: { usageId: '22222222-2222-4222-8222-222222222222', integrationId: 'primary', model: 'example-model', provider: 'openai-compatible' } },
        { projectRevision: 1, task: 'review', roleId: 'reviewer', round: 1, completedAt: '2026-12-01T10:01:00Z' }
      ];
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: /Inventory/ }).click();
    const details = page.locator('details').filter({ hasText: language === 'en' ? 'AI call checkpoints' : 'Checkpoint delle chiamate AI' });
    await expect(details).toBeVisible();
    await details.locator('summary').click();
    await expect(details.getByText(/functional-analyst/)).toBeVisible();
    await expect(details.getByText(/primary · example-model/)).toBeVisible();
    await details.screenshot({ path: resolve(dir, 'checkpoints-' + language + '.png') });
  });
}
