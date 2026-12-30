import { expect, test } from '@playwright/test';

test('Checkpoint history distinguishes the successful provider from legacy entries', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let body: unknown = [];
    if (path === '/api/projects') body = [{ value: { id, name: 'Inventory', brief: 'Track stock',
      suiteId: null, stage: 'DesignReady', platforms: ['dotnet'], features: [], artifacts: [],
      red: null, green: null, review: null }, revision: 1 }];
    else if (path === '/api/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/api/projects/' + id + '/checkpoints') body = [
      { projectRevision: 1, task: 'analysis', roleId: 'analyst', round: 1, completedAt: '2026-12-01T10:00:00Z',
        source: { usageId: '22222222-2222-4222-8222-222222222222', integrationId: 'fallback', model: 'second-model', provider: 'openai-compatible' } },
      { projectRevision: 1, task: 'review', roleId: 'reviewer', round: 1, completedAt: '2026-12-01T10:01:00Z' }
    ];
    else if (path === '/api/ai/usage/22222222-2222-4222-8222-222222222222') body = {
      id: '22222222-2222-4222-8222-222222222222', task: 'analysis', integrationId: 'fallback',
      model: 'second-model', status: 'succeeded', at: '2026-12-01T10:00:00Z', durationMs: 42,
      estimatedInputTokens: 10, inputTokens: 10, outputTokens: 5, estimatedCostUsd: null
    };
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('AI call checkpoints').click();
  await expect(page.getByText(/fallback · second-model · openai-compatible/)).toBeVisible();
  await expect(page.getByText(/Source unavailable/)).toBeVisible();
  await page.getByRole('button', { name: 'View usage' }).click();
  await expect(page.getByText(/succeeded · 10 \/ 5 tokens/)).toBeVisible();
});
