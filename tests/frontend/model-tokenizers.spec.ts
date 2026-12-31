import { expect, test } from '@playwright/test';

test('Chat and embedding tokenizers can be configured independently', async ({ page }) => {
  let settings = { language: 'en', integrations: [{ id: 'azure', baseUrl: 'https://example.com', model: 'deployment',
    secretId: 'key', provider: 'azure-openai', apiVersion: '2024-10-21' }], routes: {}, roles: [] };
  let saved = false;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let body: unknown = [];
    if (path === '/api/settings') {
      if (route.request().method() === 'PUT') {
        const payload = route.request().postDataJSON(); settings = payload.value; saved = true;
      }
      body = { value: settings, revision: saved ? 2 : 1 };
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Settings' }).click();
  await page.getByLabel('Chat tokenizer').selectOption('o200k_base');
  await page.getByLabel('Embedding tokenizer').selectOption('cl100k_base');
  await page.getByRole('button', { name: 'Save settings', exact: true }).first().click();
  await expect.poll(() => saved).toBe(true);
  expect(settings.integrations[0]).toMatchObject({ tokenizerEncoding: 'o200k_base', embeddingTokenizerEncoding: 'cl100k_base' });
});
