import { expect, test } from '@playwright/test';
import { id, project, session, proposal } from './copilot-version-review.fixture.ts';

test('Review and undo a Copilot file regeneration', async ({ page }) => {
  let sent = false, status = 'pending';
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let body: unknown = [];
    if (path === '/projects') body = [project];
    else if (path === '/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/copilot/turn') { sent = true; body = { value: session, revision: 1 }; }
    else if (path === '/copilot/sessions') body = sent ? [session] : [];
    else if (path === '/projects/' + id + '/proposals') body = sent ? [{ ...proposal, status }] : [];
    else if (path === '/copilot/proposals/proposal/decide') {
      const action = route.request().postDataJSON(); status = action.undo ? 'reverted' : 'applied'; body = project;
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByRole('textbox', { name: 'Copilot message' }).fill('Regenerate the stock file');
  await page.getByRole('button', { name: 'Send' }).click();
  const panel = page.locator('.proposal');
  await expect(panel.getByText('Regenerate src/Stock.cs')).toBeVisible();
  await panel.getByText('Preview changes').click();
  await expect(panel.getByText(/class Stock \{ int Count;/)).toBeVisible();
  await panel.getByRole('button', { name: 'Apply' }).click();
  await expect(panel.getByText('applied')).toBeVisible();
  await panel.getByRole('button', { name: 'Undo' }).click();
  await expect(panel.getByText('reverted')).toBeVisible();
});
