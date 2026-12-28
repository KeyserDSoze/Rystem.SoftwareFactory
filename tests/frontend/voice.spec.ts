import { expect, test } from '@playwright/test';

test('Dictation fills the message without sending it', async ({ page }) => {
  await page.addInitScript(() => {
    sessionStorage.setItem('factory-token', 'test-token');
    class Recognition {
      onresult: ((e: unknown) => void) | null = null;
      onend: (() => void) | null = null;
      start() { this.onresult?.({ resultIndex: 0, results: [{ isFinal: true, 0: { transcript: 'Review stock' } }] }); this.onend?.(); }
      stop() { this.onend?.(); }
      abort() { this.onend?.(); }
    }
    Object.assign(window, { SpeechRecognition: Recognition });
  });
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    await route.fulfill({ json: path === '/api/settings' ? { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 } :
      path === '/api/copilot/pages/projects' ? { suggestionsEn: [] } : [] });
  });
  await page.goto('/'); await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  page.once('dialog', d => void d.accept());
  await page.getByRole('button', { name: 'Dictate' }).click();
  await expect(page.getByRole('textbox', { name: 'Copilot message' })).toHaveValue('Review stock');
});
