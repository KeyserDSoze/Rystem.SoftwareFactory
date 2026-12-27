import { test, expect } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

for (const language of ['en', 'it']) {
  test('capture workspace ' + language, async ({ page }) => {
    const directory = resolve(process.cwd(), '../../guides/images');
    mkdirSync(directory, { recursive: true });
    await page.addInitScript(lang => localStorage.setItem('factory-language', lang), language);
    await page.goto('/');
    await expect(page.getByRole('heading', { name: 'Software Factory' })).toBeVisible();
    await page.screenshot({ path: resolve(directory, 'projects-' + language + '.png') });
    await page.getByRole('button', { name: language === 'en' ? 'Settings' : 'Impostazioni' }).click();
    await page.screenshot({ path: resolve(directory, 'settings-' + language + '.png'), fullPage: true });
    await page.getByRole('button', { name: language === 'en' ? 'AI teams' : 'Squadre AI' }).click();
    await page.screenshot({ path: resolve(directory, 'teams-' + language + '.png'), fullPage: true });
    await page.getByRole('button', { name: 'Copilot', exact: true }).click();
    await page.screenshot({ path: resolve(directory, 'copilot-' + language + '.png'), fullPage: true });
  });
}
