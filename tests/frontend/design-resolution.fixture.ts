export const id = '11111111-1111-4111-8111-111111111111';
export const project = { value: { id, name: 'Inventory', brief: 'Track stock', suiteId: null, stage: 'DesignReady',
  platforms: ['dotnet'], features: [{ id: 'stock', name: 'Stock', description: 'Manage stock', children: [] }],
  artifacts: [], red: null, green: null, review: null }, revision: 1 };
export const source = { revision: 7, value: { id: 'evaluation', projectId: id, baseRevision: 1, kind: 'design',
  mode: 'evaluate', featureId: null, phase: 'evaluated', round: 1, calls: 3,
  lineup: { creator: { id: 'analyst' }, reviewers: [{ id: 'reviewer' }], projectManager: { id: 'project-manager' } },
  ideas: [], versions: [{ round: 1, candidate: '{"features":[]}', reviews: [{ roleId: 'reviewer', findings: [
    { severity: 'minor', evidence: 'Stock description is unclear', recommendation: 'Describe stock validation' }
  ] }], acceptanceReviews: [{ roleId: 'acceptance', findings: [
    { severity: 'major', evidence: 'Missing ownership rule', recommendation: 'Clarify ownership' }
  ] }], decision: { verdict: 'revise', score: 4, reason: 'Clarify', actions: [] } }] } };
