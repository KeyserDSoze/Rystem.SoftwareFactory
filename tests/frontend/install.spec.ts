import { expect, test } from '@playwright/test';

test('installation portal selects a platform release and supports manual selection', async ({ page }) => {
  await page.route('https://api.github.com/repos/KeyserDSoze/Rystem.SoftwareFactory/releases?*', route => route.fulfill({
    json: [{ tag_name: 'factory-local-v1.0.1', assets: [{
      name: 'software-factory-local-win-arm64.zip', browser_download_url: 'https://example.test/windows.zip'
    }] }]
  }));
  await page.goto('/install.html');
  await page.locator('#os').selectOption('win');
  await page.locator('#arch').selectOption('arm64');
  await expect(page.getByRole('link', { name: /Download software-factory-local-win-arm64/ }))
    .toHaveAttribute('href', 'https://example.test/windows.zip');
  await expect(page.locator('#command')).toContainText('Factory.Local.exe install');
  await page.getByRole('button', { name: 'Italiano' }).click();
  await expect(page.getByRole('heading', { name: 'Installa Software Factory sul PC' })).toBeVisible();
});

test('portal remains usable when GitHub is unavailable', async ({ page }) => {
  await page.route('https://api.github.com/repos/KeyserDSoze/Rystem.SoftwareFactory/releases?*', route => route.abort());
  await page.goto('/install.html');
  await expect(page.getByRole('status')).toContainText('Release unavailable');
  await expect(page.getByRole('link', { name: 'All releases and checksums' })).toBeVisible();
});
