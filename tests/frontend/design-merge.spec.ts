import { expect, test } from '@playwright/test';

const id = '11111111-1111-4111-8111-111111111111';
const fork = '22222222-2222-4222-8222-222222222222';
const feature = { id: 'stock', name: 'Stock', description: 'Track stock', children: [] };
const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignApproved',
  platforms: ['dotnet'], features: [feature], artifacts: [], red: null, green: null, review: null }, revision: 3 };

test('Design conflicts require a project manager choice and reset approval', async ({ page }) => {
  let applied = false;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path.endsWith('/autopilot')) result = null;
    else if (path.endsWith('/design/forks')) result = [{ id: fork, name: 'Alternative', revision: 2, baseRevision: 2 }];
    else if (path.endsWith('/design/merge/preview')) {
      expect(route.request().postDataJSON()).toEqual({ sourceId: fork, sourceRevision: 2 });
      result = { targetRevision: 3, sourceId: fork, sourceRevision: 2, orderConflict: false, oursOrder: ['stock'], theirsOrder: ['stock'],
        changes: [{ id: 'stock', base: feature, ours: { ...feature, name: 'Local' }, theirs: { ...feature, name: 'Incoming' }, merged: null, conflict: true }] };
    } else if (path.endsWith('/design/merge')) {
      expect(route.request().postDataJSON()).toEqual({ revision: 3, sourceId: fork, sourceRevision: 2,
        resolutions: [{ id: 'stock', choice: 'theirs' }], orderChoice: null, platformChoice: null });
      applied = true; result = { ...project, revision: 4, value: { ...project.value, stage: 'DesignReady' } };
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('Design forks and merge').click();
  await page.getByRole('button', { name: 'Preview design merge' }).click();
  const apply = page.getByRole('button', { name: 'Apply design merge' });
  await expect(apply).toBeDisabled();
  await page.getByRole('button', { name: 'theirs', exact: true }).click();
  await expect(apply).toBeEnabled();
  page.once('dialog', d => void d.accept());
  await apply.click();
  await expect.poll(() => applied).toBe(true);
});

test('Software roles can be added without joining default squads', async ({ page }) => {
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/settings') result = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/team/roles/catalog') result = [{ id: 'security-engineer', nameEn: 'Security engineer', nameIt: 'Ingegnere sicurezza',
      areaEn: 'Security', areaIt: 'Sicurezza', task: 'review', instructions: 'Assess security.' }];
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'AI teams' }).click();
  await page.getByLabel('Catalog role').selectOption('security-engineer');
  await page.getByRole('button', { name: 'Add role' }).click();
  await expect(page.getByLabel('ID', { exact: true }).last()).toHaveValue('security-engineer');
  await expect(page.getByRole('checkbox', { name: /default/i }).last()).not.toBeChecked();
});
