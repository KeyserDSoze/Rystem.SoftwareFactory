import { expect, test } from '@playwright/test';

test('opens the project workspace and settings', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Software Factory' })).toBeVisible();
  await page.getByRole('button', { name: 'Settings' }).click();
  await expect(page.getByRole('heading', { name: 'AI routing' })).toBeVisible();
});
