import { expect, test } from '@playwright/test';

const id = '11111111-1111-4111-8111-111111111111';
const fork = '22222222-2222-4222-8222-222222222222';
const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'CodeReady',
  platforms: ['dotnet'], features: [], artifacts: [], red: { passed: false }, green: null, review: null }, revision: 3 };

test('A file conflict needs an explicit resolution before merge', async ({ page }) => {
  let merged = false;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path.endsWith('/autopilot')) result = null;
    else if (path === '/projects/' + id + '/forks') result = [{ id: fork, name: 'Candidate', revision: 2, baseRevision: 1 }];
    else if (path.endsWith('/merge/preview')) {
      expect(route.request().postDataJSON()).toEqual({ sourceId: fork, sourceRevision: 2 });
      result = { targetRevision: 3, sourceId: fork, sourceRevision: 2,
        files: [{ path: 'src/Stock.cs', base: 'original', ours: 'ours', theirs: 'theirs', merged: null, conflict: true }] };
    } else if (path.endsWith('/merge')) {
      expect(route.request().postDataJSON()).toEqual({ revision: 3, sourceId: fork, sourceRevision: 2,
        resolutions: [{ path: 'src/Stock.cs', content: 'theirs' }] });
      merged = true; result = { ...project, revision: 4 };
    } else if (path === '/copilot/pages/project') result = { suggestionsEn: ['Explain dependencies'] };
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('Project forks and merge').click();
  await page.getByRole('button', { name: 'Preview merge' }).click();
  const apply = page.getByRole('button', { name: 'Apply merge' });
  await expect(apply).toBeDisabled();
  await page.getByRole('button', { name: 'theirs', exact: true }).click();
  await expect(apply).toBeEnabled();
  page.once('dialog', d => void d.accept());
  await apply.click();
  await expect.poll(() => merged).toBe(true);
});

test('Page suggestions fill the Copilot message', async ({ page }) => {
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    const body = path === '/api/settings' ? { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 } :
      path === '/api/copilot/pages/projects' ? { suggestionsEn: ['Summarize my projects'] } : [];
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Copilot', exact: true }).click();
  await page.getByRole('button', { name: 'Summarize my projects' }).click();
  await expect(page.getByRole('textbox', { name: 'Copilot message' })).toHaveValue('Summarize my projects');
});
