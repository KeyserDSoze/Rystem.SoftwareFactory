import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { exampleTrace } from './ai-request-traces.fixture.ts';

for (const language of ['en', 'it']) {
  test('capture AI request trace ' + language, async ({ page }, testInfo) => {
    const dir = resolve(testInfo.config.rootDir, '../../guides/images'); mkdirSync(dir, { recursive: true });
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      const body = path === '/api/settings' ? { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 }
        : path === '/api/ai/traces' ? [exampleTrace] : [];
      await route.fulfill({ json: body });
    });
    await page.goto('/');
    await page.getByRole('button', { name: language === 'it' ? 'Impostazioni' : 'Settings' }).click();
    await page.getByText(language === 'it' ? 'Tracce delle richieste' : 'Request traces', { exact: true }).click();
    const trace = page.locator('details.job').filter({ hasText: 'analysis' });
    await trace.locator('summary').click();
    await expect(trace.getByText(/http-429/)).toBeVisible();
    await page.locator('section').filter({ has: page.getByRole('heading', { name: language === 'it' ? 'Utilizzo AI' : 'AI usage' }) })
      .screenshot({ path: resolve(dir, 'ai-request-traces-' + language + '.png') });
  });
}
