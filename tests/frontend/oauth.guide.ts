import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture OAuth settings ' + language, async ({ page }) => {
    const dir = resolve(process.cwd(), '../../guides/images'); mkdirSync(dir, { recursive: true });
    await page.addInitScript(lang => {
      localStorage.setItem('factory-language', lang); sessionStorage.setItem('factory-token', 'guide-token');
    }, language);
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname;
      let body: unknown = [];
      if (path === '/api/settings') body = { value: { language, integrations: [], routes: {}, roles: [] }, revision: 1 };
      if (path === '/api/oauth') body = [
        { provider: 'github', configured: true, connected: true, expiresAt: null },
        { provider: 'google', configured: true, connected: false, expiresAt: null },
        { provider: 'onedrive', configured: false, connected: false, expiresAt: null }
      ];
      await route.fulfill({ json: body });
    });
    await page.goto('/'); await page.getByRole('button', { name: language === 'en' ? 'Settings' : 'Impostazioni' }).click();
    const card = page.locator('section.ui-card').filter({ has: page.getByRole('heading', {
      name: language === 'en' ? 'OAuth connections' : 'Connessioni OAuth' }) });
    await expect(card.getByText('GitHub')).toBeVisible();
    await card.screenshot({ path: resolve(dir, 'oauth-' + language + '.png') });
  });
}
