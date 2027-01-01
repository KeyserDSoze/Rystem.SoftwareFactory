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
    maxRetries?: number; nativeTools?: boolean; maxInputTokens?: number | null; maxOutputTokens?: number | null; inputPricePerMillion?: number | null; outputPricePerMillion?: number | null; embeddingModel?: string | null; embeddingPricePerMillion?: number | null; streamingTools?: boolean;
    tokenizerEncoding?: string | null; embeddingTokenizerEncoding?: string | null }[];
  routes: Record<string, { integrationId: string }[]>;
  roles: { id: string; instructions: string; task: string; targets?: { integrationId: string }[]; includeInDefaultSquads?: boolean }[];
  squads?: { id: string; task: string; roleIds: string[]; rounds: number }[] | null;
  projectTeamProfiles?: ProjectTeamProfile[] | null;
  projectTeamPresets?: ProjectTeamPreset[] | null;
  embeddingIntegrationId?: string | null; useSemanticContext?: boolean;
  projectTeamDefaults?: Partial<Record<ProjectWorkKind, string>> | null;
};
export type ProjectWorkKind = 'design' | 'scaffold' | 'tests' | 'code' | 'review';
export type AcceptanceProfile = { reviewerRoleIds: string[]; projectManagerRoleId: string; maxRounds: number; minimumScore: number;
  criteriaTargets?: Record<string, number> | null; minimumReviewerAverage?: number | null; minimumReviewerVotes?: number };
export type WorkBudget = { maxCalls?: number | null; maxCostUsd?: number | null; maxMinutes?: number | null };
export type ProjectTeamProfile = { kind: ProjectWorkKind; creatorRoleId: string; reviewerRoleIds: string[]; projectManagerRoleId: string; maxRounds: number; minimumScore: number; criteriaTargets?: Record<string, number>; minimumReviewerAverage?: number | null; minimumReviewerVotes?: number; consultantRoleIds?: string[]; maxResearchRequests?: number; acceptance?: AcceptanceProfile | null; budget?: WorkBudget | null };
export type ProjectTeamPatch = Partial<Omit<ProjectTeamProfile, 'kind'>> & { clearReviewerAverage?: boolean; clearAcceptance?: boolean; clearBudget?: boolean };
export type ProjectTeamPreset = { id: string; name: string; kind: ProjectWorkKind; baseId: string | null; overrides: ProjectTeamPatch };
export type ProjectTeamSelection = { presetIds: Partial<Record<ProjectWorkKind, string>> };
export type StakeholderPersona = { id: string; name: string; role: string; goals: string[]; constraints: string[] };
export type WorkFinding = { severity: string; evidence: string; recommendation: string };
export type DesignResolution = { sourceRunId: string; sourceRunRevision: number; findings: { index: number; roleId: string; stage: string; finding: WorkFinding }[] };
export type ProjectWorkRun = { id: string; projectId: string; baseRevision: number; kind: ProjectWorkKind; featureId: string | null;
  phase: string; round: number; calls: number; createdAt: string; message: string | null; mode?: 'create' | 'evaluate' | 'complete' | 'complete-fields' | 'resolve' | 'refine' | 'rewrite'; resolution?: DesignResolution | null; objective?: string | null; artifactPaths?: string[] | null;
  lineup: { creator: { id: string }; reviewers: { id: string }[]; projectManager: { id: string }; maxRounds: number; minimumScore: number; criteriaTargets?: Record<string, number>; minimumReviewerAverage?: number | null; minimumReviewerVotes?: number };
  ideas: { roleId: string; round: number; text: string }[]; selectedIdeaIndexes?: number[] | null;
  consultations?: { roleId: string; round: number; text: string }[] | null;
  research?: { request: { query: string; reason: string }; noteId: string | null; outcome: string }[] | null;
  versions: { round: number; candidate: string; reviews: { roleId: string; score?: number | null; criteria?: Record<string, number> | null; findings: WorkFinding[] }[];
    decision: { verdict: string; score: number; reason: string; actions: { finding: number; decision: string; reason: string; fix: string }[];
      choices?: { question: string; alternatives: string[]; recommended: number }[] | null } | null;
    acceptanceReviews?: { roleId: string; score?: number | null; criteria?: Record<string, number> | null; findings: WorkFinding[] }[] | null;
    acceptanceDecision?: { verdict: string; score: number; reason: string } | null }[];
  acceptance?: { reviewers: { id: string }[]; projectManager: { id: string }; maxRounds: number } | null; budget?: WorkBudget | null;
  choiceMode?: string; choiceAnswers?: { round: number; question: string; answer: string; recommended: boolean }[] | null;
  stakeholderHistory?: { firstCall: number; phase: string; round: number; stakeholders: { revision: number; personas: StakeholderPersona[] } }[] | null;
  guidanceHistory?: { firstCall: number; phase: string; round: number; guidance: { text: string; revision: number } }[] | null };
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
export async function request<T>(path: string, method = 'GET', body?: unknown, signal?: AbortSignal): Promise<T> {
  const token = authorization();
  const response = await fetch(apiBase() + '/api' + path, {
    method, signal, headers: { Authorization: 'Bearer ' + token, ...(body ? { 'Content-Type': 'application/json' } : {}) },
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

export async function streamCopilot<T>(body: unknown, onDelta: (text: string) => void): Promise<Stored<T>> {
  const response = await fetch(apiBase() + '/api/copilot/stream', {
    method: 'POST', headers: { Authorization: 'Bearer ' + authorization(), 'Content-Type': 'application/json' },
    body: JSON.stringify(body)
  });
  if (!response.ok || !response.body) throw new Error('Streaming request failed.');
  const reader = response.body.getReader(), decoder = new TextDecoder();
  let pending = '', result: Stored<T> | null = null;
  try {
    for (;;) {
      const { done, value } = await reader.read();
      pending += decoder.decode(value, { stream: !done });
      let end: number;
      while ((end = pending.indexOf('\n')) >= 0) {
        const line = pending.slice(0, end).replace(/\r$/, ''); pending = pending.slice(end + 1);
        if (!line.startsWith('data:')) continue;
        const event = JSON.parse(line.slice(5).trim()) as { kind: string; text?: string; session?: Stored<T> };
        if (event.kind === 'error') throw new Error(event.text ?? 'Streaming failed.');
        if (event.kind === 'delta') onDelta(event.text ?? '');
        if (event.kind === 'complete' && event.session) result = event.session;
      }
      if (done) break;
    }
  } finally { await reader.cancel().catch(() => undefined); }
  if (!result) throw new Error('Streaming ended before the reply was saved.');
  return result;
}
