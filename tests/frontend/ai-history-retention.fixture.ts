export const candidate = { kind: 'trace', id: '11111111-1111-4111-8111-111111111111',
  revision: 4, at: '2026-01-01T10:00:00Z', status: 'succeeded' };
export const preview = { days: 90, cutoff: '2026-10-02T12:00:00Z', candidates: [candidate] };
export const receipt = { id: '22222222-2222-4222-8222-222222222222',
  deleted: [{ kind: candidate.kind, id: candidate.id, revision: candidate.revision }] };
