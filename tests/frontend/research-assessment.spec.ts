import { expect, test } from '@playwright/test';

test('Source reliability is reviewed independently and saved with the note revision', async ({ page }) => {
  const id = '11111111-1111-4111-8111-111111111111';
  const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'Draft',
    platforms: ['dotnet'], features: [], artifacts: [], red: null, green: null, review: null }, revision: 1 };
  let note: Record<string, unknown> = { id: 'note', topic: 'Units', finding: 'Use integers', status: 'pending', decision: null,
    sources: [{ url: 'https://example.com/spec', evidence: 'Integer units' }, { url: 'https://other.example/spec', evidence: 'Units' }] };
  let revision = 1;
  await page.addInitScript(() => sessionStorage.setItem('factory-token', 'test-token'));
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname.replace('/api', '');
    let body: unknown = [];
    if (path === '/projects') body = [project];
    else if (path === '/settings') body = { value: { language: 'en', integrations: [], routes: {}, roles: [] }, revision: 1 };
    else if (path === '/projects/' + id + '/research') body = [{ value: note, revision }];
    else if (path === '/research/note/assess-source') {
      const request = route.request().postDataJSON();
      expect(request).toEqual({ revision: 1, sourceIndex: 0, assessment: {
        verdict: 'reliable', authority: 'strong', relevance: 'strong', currency: 'uncertain', corroboration: 'strong',
        reason: 'Maintained specification', corroboratingSourceIndexes: [1]
      } });
      note = { ...note, sourceAssessments: [{ ...request.assessment, sourceIndex: 0, assessedAt: '2026-01-01T10:00:00Z' }] };
      revision = 2; body = { value: note, revision };
    }
    await route.fulfill({ json: body });
  });
  await page.goto('/');
  await page.getByRole('button', { name: /Inventory/ }).click();
  await page.getByText('Research and sources', { exact: false }).first().click();
  const assessment = page.locator('details.job').filter({ has: page.getByText('Source reliability assessment', { exact: true }) }).first();
  await assessment.locator('summary').click();
  const save = assessment.getByRole('button', { name: 'Save assessment' });
  await expect(save).toBeDisabled();
  await assessment.getByLabel('Overall verdict').selectOption('reliable');
  await assessment.getByLabel('Authority').selectOption('strong');
  await assessment.getByLabel('Relevance').selectOption('strong');
  await assessment.getByLabel('Currency').selectOption('uncertain');
  await assessment.getByLabel('Corroboration').selectOption('strong');
  await assessment.getByLabel('Assessment reason').fill('Maintained specification');
  await expect(save).toBeDisabled();
  await assessment.getByLabel('Source 2').check();
  await save.click();
  await expect(page.getByText('Source reliability assessment · Reliable')).toBeVisible();
  await expect(page.getByText('Units · pending')).toBeVisible();
});
