import type { Stage } from './stages';
export type Feature = { id: string; name: string; description: string; children: Feature[]; dependsOn?: string[]; acceptanceCriteria?: string[]; flows?: { id: string; description: string; featureIds: string[]; steps: string[]; expected: string }[] };
export type Project = {
  id: string; name: string; brief: string; suiteId: string | null; stage: Stage;
  platforms: string[]; features: Feature[]; artifacts: { path: string; content: string }[];
  red: { passed: boolean; summary: string; recordedAt: string } | null;
  green: { passed: boolean; summary: string; recordedAt: string } | null; review: string | null;
  repository?: { repository: string; branch: string; commit: string; skipped: string[] } | null;
};
export type Stored<T> = { value: T; revision: number };
export type Suite = { id: string; name: string };
export type Settings = {
  language: string;
  integrations: { id: string; baseUrl: string; model: string; secretId: string; provider?: string; apiVersion?: string | null;
    maxRetries?: number; nativeTools?: boolean; maxInputTokens?: number | null; maxOutputTokens?: number | null; inputPricePerMillion?: number | null; outputPricePerMillion?: number | null }[];
  routes: Record<string, { integrationId: string }[]>;
  roles: { id: string; instructions: string; task: string; targets?: { integrationId: string }[]; includeInDefaultSquads?: boolean }[];
  squads?: { id: string; task: string; roleIds: string[]; rounds: number }[] | null;
  projectTeamProfiles?: ProjectTeamProfile[] | null;
  projectTeamPresets?: ProjectTeamPreset[] | null;
  projectTeamDefaults?: Partial<Record<ProjectWorkKind, string>> | null;
};
export type ProjectWorkKind = 'design' | 'scaffold' | 'tests' | 'code' | 'review';
export type ProjectTeamProfile = { kind: ProjectWorkKind; creatorRoleId: string; reviewerRoleIds: string[]; projectManagerRoleId: string; maxRounds: number; minimumScore: number; criteriaTargets?: Record<string, number>; minimumReviewerAverage?: number | null; minimumReviewerVotes?: number; consultantRoleIds?: string[]; maxResearchRequests?: number };
export type ProjectTeamPatch = Partial<Omit<ProjectTeamProfile, 'kind'>> & { clearReviewerAverage?: boolean };
export type ProjectTeamPreset = { id: string; name: string; kind: ProjectWorkKind; baseId: string | null; overrides: ProjectTeamPatch };
export type ProjectTeamSelection = { presetIds: Partial<Record<ProjectWorkKind, string>> };
export type ProjectWorkRun = { id: string; projectId: string; baseRevision: number; kind: ProjectWorkKind; featureId: string | null;
  phase: string; round: number; calls: number; createdAt: string; message: string | null;
  lineup: { creator: { id: string }; reviewers: { id: string }[]; projectManager: { id: string }; maxRounds: number; minimumScore: number; criteriaTargets?: Record<string, number>; minimumReviewerAverage?: number | null; minimumReviewerVotes?: number };
  ideas: { roleId: string; round: number; text: string }[];
  consultations?: { roleId: string; round: number; text: string }[] | null;
  research?: { request: { query: string; reason: string }; noteId: string | null; outcome: string }[] | null;
  versions: { round: number; candidate: string; reviews: { roleId: string; score?: number | null; criteria?: Record<string, number> | null; findings: { severity: string; evidence: string; recommendation: string }[] }[];
    decision: { verdict: string; score: number; reason: string; actions: { finding: number; decision: string; reason: string; fix: string }[] } | null }[] };
export type Decision = { id: string; topic: string; decision: string; reason: string; at: string; runId: string | null };
export type Autopilot = { projectId: string; status: string; repairs: number; maxRepairs: number; message: string | null;
  maxAiCalls: number; autoApproveDesign: boolean; autoApproveScaffold: boolean; useTeamWorkflow?: boolean; autoApplyTeamWork?: boolean };
export type PlanStep = { task: string; roles: string[]; rounds: number; calls: number };
export type VerificationCheck = { name: string; status: string; platform: string };
export type Job = { id: string; projectRevision: number; phase: string; status: string; summary: string | null;
  workerId?: string | null; report?: { archiveSha256: string; checks: VerificationCheck[]; flowCoverage?: { flowId: string; checks: string[] }[] } | null };
export type Worker = { id: string; name: string; capabilities: string[]; createdAt: string; enabled: boolean };
export const tasks = ['brainstorm', 'analysis', 'test-design', 'implementation', 'review', 'copilot'];
export const defaultSettings: Settings = {
  language: 'en', integrations: [], routes: Object.fromEntries(tasks.map(t => [t, []])), squads: [],
  roles: [
    { id: 'brainstormer', instructions: 'Propose diverse feature ideas and identify assumptions.', task: 'brainstorm' },
    { id: 'functional-analyst', instructions: 'Refine features into testable requirements.', task: 'analysis' },
    { id: 'test-engineer', instructions: 'Design tests before implementation.', task: 'test-design' },
    { id: 'developer', instructions: 'Implement using DDD and TDD.', task: 'implementation' },
    { id: 'reviewer', instructions: 'Review behavior and test coverage.', task: 'review' },
    { id: 'project-manager', instructions: 'Decide whether the work can proceed and address findings.', task: 'review', includeInDefaultSquads: false }
  ]
};
export function normalizeApiBase(value: string): string {
  if (!value.trim()) return '';
  const url = new URL(value.trim());
  if ((url.protocol !== 'https:' && !(url.protocol === 'http:' && ['localhost', '127.0.0.1', '[::1]'].includes(url.hostname))) ||
      url.username || url.password || url.search || url.hash) throw new Error('Use an HTTPS API URL or a loopback HTTP URL.');
  return url.href.replace(/\/$/, '');
}
export function apiBase(): string {
  const base = normalizeApiBase(sessionStorage.getItem('factory-api-base') ?? import.meta.env.VITE_FACTORY_API_URL ?? '');
  if (!base && import.meta.env.VITE_FACTORY_REQUIRE_API_URL === 'true') throw new Error('Configure the HTTPS API URL first.');
  return base;
}
function authorization(): string {
  const base = apiBase();
  const tokenBase = sessionStorage.getItem('factory-token-base');
  // Existing local sessions predate URL binding. Never reuse them for a remote API.
  return tokenBase === base || (tokenBase === null && base === '')
    ? sessionStorage.getItem('factory-token') ?? '' : '';
}
export async function request<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const token = authorization();
  const response = await fetch(apiBase() + '/api' + path, {
    method, headers: { Authorization: 'Bearer ' + token, ...(body ? { 'Content-Type': 'application/json' } : {}) },
    ...(body ? { body: JSON.stringify(body) } : {})
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new Error(problem?.error ?? (response.status === 401 ? 'Access token required or invalid.' : 'Request failed (' + response.status + ').'));
  }
  return response.status === 204 ? undefined as T : await response.json() as T;
}
export async function download(id: string) {
  const response = await fetch(apiBase() + '/api/projects/' + id + '/archive', {
    headers: { Authorization: 'Bearer ' + authorization() }
  });
  if (!response.ok) throw new Error('Archive download failed.');
  const url = URL.createObjectURL(await response.blob());
  const link = document.createElement('a');
  link.href = url; link.download = 'factory-' + id + '.zip'; link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
