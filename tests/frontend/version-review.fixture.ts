export const id = '11111111-1111-4111-8111-111111111111';
export const current = { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'GreenVerified',
  platforms: ['dotnet'], features: [], artifacts: [{ path: 'src/Stock.cs', content: 'current implementation' }],
  red: { passed: false, summary: 'Expected failure', recordedAt: '2026-01-01T10:00:00Z' }, green: null, review: null };
export const historical = { ...current, stage: 'RedVerified', artifacts: [{ path: 'src/Stock.cs', content: 'old implementation' }] };
export const diff = { from: 2, to: 3, fromStage: 'RedVerified', toStage: 'GreenVerified',
  featuresChanged: false, platformsChanged: false, files: [{ path: 'src/Stock.cs', change: 'modified', fromLength: 18, toLength: 22 }] };
export const proposal = { id: 'proposal', baseRevision: 3, path: 'src/Stock.cs', before: 'current implementation',
  after: 'regenerated implementation', status: 'pending' };
