export const id = '11111111-1111-4111-8111-111111111111';
export const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'GreenVerified',
  platforms: ['dotnet'], features: [], artifacts: [{ path: 'src/Stock.cs', content: 'class Stock { }' }],
  red: { passed: false, summary: 'Expected failure', recordedAt: '2026-01-01T00:00:00Z' } }, revision: 3 };
export const session = { id: 'session', updatedAt: '2026-01-01T00:00:00Z', messages: [
  { role: 'user', text: 'Regenerate the stock file from revision 2', tools: [] },
  { role: 'assistant', text: 'Review the proposed file.', tools: ['propose_file_regeneration'], proposalId: 'proposal' }
] };
export const proposal = { id: 'proposal', description: 'Regenerate src/Stock.cs', status: 'pending',
  beforeStage: 'GreenVerified', afterStage: 'CodeReady', beforeFeatures: [], afterFeatures: [],
  changes: [{ path: 'src/Stock.cs', before: 'class Stock { }', after: 'class Stock { int Count; }' }] };
