import type { Stage } from './stages';
export type Feature = { id: string; name: string; description: string; children: Feature[]; acceptanceCriteria?: string[]; flows?: { id: string; description: string; featureIds: string[]; steps: string[]; expected: string }[] };
export type Project = {
  id: string; name: string; brief: string; suiteId: string | null; stage: Stage;
  platforms: string[]; features: Feature[]; artifacts: { path: string; content: string }[];
  red: { passed: boolean; summary: string; recordedAt: string } | null;
  green: { passed: boolean; summary: string; recordedAt: string } | null; review: string | null;
};
export type Stored<T> = { value: T; revision: number };
export type Suite = { id: string; name: string };
export type Settings = {
  language: string;
  integrations: { id: string; baseUrl: string; model: string; secretId: string; provider?: string; apiVersion?: string | null }[];
  routes: Record<string, { integrationId: string }[]>;
  roles: { id: string; instructions: string; task: string; targets?: { integrationId: string }[] }[];
};
export type Autopilot = { projectId: string; status: string; repairs: number; maxRepairs: number; message: string | null };
export type Job = { id: string; projectRevision: number; phase: string; status: string; summary: string | null };
export const tasks = ['brainstorm', 'analysis', 'test-design', 'implementation', 'review'];
export const defaultSettings: Settings = {
  language: 'en', integrations: [], routes: Object.fromEntries(tasks.map(t => [t, []])),
  roles: [
    { id: 'brainstormer', instructions: 'Propose diverse feature ideas and identify assumptions.', task: 'brainstorm' },
    { id: 'functional-analyst', instructions: 'Refine features into testable requirements.', task: 'analysis' },
    { id: 'test-engineer', instructions: 'Design tests before implementation.', task: 'test-design' },
    { id: 'developer', instructions: 'Implement using DDD and TDD.', task: 'implementation' },
    { id: 'reviewer', instructions: 'Review behavior and test coverage.', task: 'review' }
  ]
};
export async function request<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const token = sessionStorage.getItem('factory-token') ?? '';
  const response = await fetch('/api' + path, {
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
  const response = await fetch('/api/projects/' + id + '/archive', {
    headers: { Authorization: 'Bearer ' + (sessionStorage.getItem('factory-token') ?? '') }
  });
  if (!response.ok) throw new Error('Archive download failed.');
  const url = URL.createObjectURL(await response.blob());
  const link = document.createElement('a');
  link.href = url; link.download = 'factory-' + id + '.zip'; link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
