import { expect, test } from '@playwright/test';

const id = '11111111-1111-4111-8111-111111111111';
const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
  platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
const settings = { language: 'en', integrations: [], routes: {}, roles: [
  { id: 'analyst', instructions: 'Analyze', task: 'analysis' },
  { id: 'reviewer', instructions: 'Review', task: 'review' },
  { id: 'project-manager', instructions: 'Decide', task: 'review' }
], projectTeamPresets: [
  { id: 'standard', name: 'Standard', kind: 'design', baseId: null,
    overrides: { creatorRoleId: 'analyst', reviewerRoleIds: ['reviewer'], projectManagerRoleId: 'project-manager', maxRounds: 3, minimumScore: 8 } }
], projectTeamDefaults: { design: 'standard' } };

test('A variation inherits its parent and is saved with only explicit overrides', async ({ page }) => {
  let saved: unknown;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let result: unknown = [];
    if (path === '/api/settings') {
      if (route.request().method() === 'PUT') { saved = route.request().postDataJSON(); result = { ...(saved as object), revision: 2 }; }
      else result = { value: settings, revision: 1 };
    }
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'AI teams' }).click();
  await page.getByText('Standard · design').click();
  await page.getByRole('button', { name: 'Add variation' }).click();
  await page.getByText('New variation · design').click();
  const variation = page.locator('details.team-card').filter({ has: page.getByText('New variation · design', { exact: true }) });
  await expect(variation.getByText('Inherited or default · 3')).toBeVisible();
  await variation.getByRole('checkbox', { name: 'Maximum rounds', exact: true }).check();
  await variation.getByRole('spinbutton', { name: 'Maximum rounds' }).fill('1');
  await page.getByRole('button', { name: 'Save settings' }).click();
  await expect.poll(() => !!saved).toBe(true);
  const payload = saved as { value: { projectTeamPresets: { baseId: string; overrides: object }[] } };
  expect(payload.value.projectTeamPresets[1]).toMatchObject({ baseId: 'standard', overrides: { maxRounds: 1 } });
  expect(payload.value.projectTeamPresets[1].overrides).toEqual({ maxRounds: 1 });
});

test('Project selection is revision checked and refreshes the work plan', async ({ page }) => {
  let saved: unknown; let plans = 0;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let result: unknown = [];
    if (path === '/projects') result = [project];
    else if (path === '/settings') result = { value: settings, revision: 1 };
    else if (path === '/projects/' + id + '/team') {
      if (route.request().method() === 'PUT') {
        saved = route.request().postDataJSON(); result = { value: { presetIds: { design: 'standard' } }, revision: 2 };
      } else result = { value: { presetIds: {} }, revision: 1 };
    } else if (path.endsWith('/work/plan')) { plans++; result = []; }
    else if (path.endsWith('/autopilot')) result = null;
    await route.fulfill({ json: result });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('Project team presets').click();
  const card = page.locator('details.team-card').filter({ hasText: 'Project team presets' });
  await card.getByLabel('design').selectOption('standard');
  const before = plans;
  await card.getByRole('button', { name: 'Save project team' }).click();
  await expect.poll(() => saved).toEqual({ revision: 1, presetIds: { design: 'standard' } });
  await expect.poll(() => plans).toBeGreaterThan(before);
});
