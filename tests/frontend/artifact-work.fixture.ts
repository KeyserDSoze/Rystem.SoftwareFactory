export const id = '11111111-1111-4111-8111-111111111111';
export const examples = {
  scaffold: { stage: 'ScriptReady', path: 'docs/design.md', other: 'docs/other.md' },
  tests: { stage: 'TestsReady', path: 'tests/Stock.cs', other: 'tests/Other.cs' },
  code: { stage: 'CodeReady', path: 'src/Stock.cs', other: 'src/Other.cs' }
} as const;
export type Kind = keyof typeof examples;
export const projectFor = (kind: Kind) => ({ revision: 3, value: {
  id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: examples[kind].stage,
  platforms: ['dotnet'], features: [{ id: 'stock', name: 'Stock', description: 'Manage stock', children: [] }],
  artifacts: [{ path: examples[kind].path, content: 'Existing' }, { path: examples[kind].other, content: 'Other' }],
  red: null, green: null, review: null
} });
export const evaluation = (kind: Kind) => ({ revision: 7, value: {
  id: 'evaluation', projectId: id, baseRevision: 3, kind, mode: 'evaluate', featureId: null,
  artifactPaths: [examples[kind].path], phase: 'evaluated', round: 1, calls: 3,
  lineup: { creator: { id: 'lead' }, reviewers: [{ id: 'reviewer' }], projectManager: { id: 'manager' } },
  ideas: [], versions: [{ round: 1, candidate: '{}', reviews: [{ roleId: 'reviewer', findings: [
    { severity: 'minor', evidence: 'Missing behavior', recommendation: 'Clarify behavior' }
  ] }], decision: { verdict: 'revise', score: 4, reason: 'Clarify', actions: [] } }]
} });
