import { expect, test } from '@playwright/test';

test('Streaming Copilot saves the completed response', async ({ page }) => {
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  let streamed = false;
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    if (path === '/api/copilot/stream') {
      streamed = true;
      const session = { value: { id: 'session', updatedAt: new Date().toISOString(), messages: [
        { role: 'user', text: 'Hello', tools: [] }, { role: 'assistant', text: 'Hello world', tools: [] }
      ] }, revision: 1 };
      await route.fulfill({ contentType: 'text/event-stream', body: [
        { kind: 'delta', text: 'Hello ' }, { kind: 'delta', text: 'world' }, { kind: 'complete', session }
      ].map(e => 'data: ' + JSON.stringify(e) + '\n\n').join('') });
    } else await route.fulfill({ json: path === '/api/settings' ? { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 } :
      path === '/api/copilot/stream-available' ? true : path === '/api/copilot/pages/projects' ? { suggestionsEn: [] } : [] });
  });
  await page.goto('/'); await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByLabel('Stream replies').check();
  await page.getByRole('textbox', { name: 'Copilot message' }).fill('Hello');
  await page.getByRole('button', { name: 'Send', exact: true }).click();
  await expect(page.getByText('Hello world')).toBeVisible();
  expect(streamed).toBe(true);
});
