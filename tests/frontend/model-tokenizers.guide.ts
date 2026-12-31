import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture model tokenizer settings ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    const settings = { language, integrations: [{ id: 'azure', baseUrl: 'https://example.com', model: 'deployment',
      secretId: 'key', provider: 'azure-openai', apiVersion: '2024-10-21', embeddingModel: 'embedding',
      tokenizerEncoding: 'o200k_base', embeddingTokenizerEncoding: 'cl100k_base' }], routes: {}, roles: [] };
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      await route.fulfill({ json: path === '/api/settings' ? { value: settings, revision: 1 } : [] });
    });
    await page.goto('/');
    await page.getByRole('button', { name: language === 'it' ? 'Impostazioni' : 'Settings' }).click();
    const chat = page.getByLabel(language === 'it' ? 'Tokenizer chat' : 'Chat tokenizer');
    await expect(chat).toHaveValue('o200k_base');
    await expect(page.getByLabel(language === 'it' ? 'Tokenizer embedding' : 'Embedding tokenizer')).toHaveValue('cl100k_base');
    await chat.locator('../..').screenshot({ path: resolve(dir, 'model-tokenizers-' + language + '.png') });
  });
}
