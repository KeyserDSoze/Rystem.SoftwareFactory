import { expect, test } from '@playwright/test';

test('local handoff removes the fragment and binds the token to the local API', async ({ page }) => {
  const token = 'a'.repeat(64);
  await page.route('**/api/**', route => route.fulfill({ json: [] }));
  await page.goto('/#factory-connect=' + token);
  await expect(page).toHaveURL('http://127.0.0.1:4173/');
  expect(await page.evaluate(() => sessionStorage.getItem('factory-token'))).toBe(token);
  expect(await page.evaluate(() => sessionStorage.getItem('factory-token-base'))).toBe('');
});

test('invalid local handoff is discarded', async ({ page }) => {
  await page.goto('/#factory-connect=invalid');
  await expect(page).toHaveURL('http://127.0.0.1:4173/');
  expect(await page.evaluate(() => sessionStorage.getItem('factory-token'))).toBeNull();
});
