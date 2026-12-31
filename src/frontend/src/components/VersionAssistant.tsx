import { useEffect, useState } from 'react';
import { request, type Project } from '../lib/api';
import { Button } from './ui/button';
import { Textarea } from './ui/input';

type Comparison = { from: number; to: number; fromStage: string; toStage: string; featuresChanged: boolean;
  platformsChanged: boolean; files: { path: string; change: string; fromLength: number | null; toLength: number | null }[] };
type Proposal = { id: string; baseRevision: number; path: string; before: string; after: string;
  status: 'pending' | 'applied' | 'rejected' | 'reverted' };
type Version = { revision: number; stage: string };

export function VersionAssistant({ projectId, revision, current, starting, from, versions, italian, blocked, onChanged }: {
  projectId: string; revision: number; from: number | null; versions: Version[]; italian: boolean;
  current: Project; starting: Project | null; blocked: boolean; onChanged: () => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [to, setTo] = useState('');
  const [path, setPath] = useState('');
  const [diff, setDiff] = useState<Comparison | null>(null);
  const [destinationProject, setDestinationProject] = useState<Project | null>(null);
  const [instructions, setInstructions] = useState('');
  const [explanation, setExplanation] = useState('');
  const [proposal, setProposal] = useState<Proposal | null>(null);
  const [proposals, setProposals] = useState<Proposal[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const base = '/projects/' + projectId + '/version-comparison';
  const destination = to ? Number(to) : revision;
  const canRegenerate = path.startsWith('tests/')
    ? ['ScriptApproved', 'TestsReady', 'RedVerified', 'CodeReady', 'GreenVerified', 'Reviewed'].includes(current.stage)
    : path.startsWith('src/') && ['RedVerified', 'CodeReady', 'GreenVerified', 'Reviewed'].includes(current.stage) && current.red?.passed === false;
  useEffect(() => { setProposal(null); setProposals([]); setInstructions(''); }, [projectId]);
  useEffect(() => {
    let active = true;
    void request<Proposal[]>(base + '/proposals').then(items => {
      if (!active) return;
      setProposals(items); setProposal(old => items.find(p => p.id === old?.id) ?? items[0] ?? null);
    }).catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [base, revision]);
  useEffect(() => {
    setTo(''); setPath(''); setExplanation('');
  }, [from, projectId]);
  useEffect(() => {
    let active = true;
    setDestinationProject(null);
    if (to) void request<{ project: Project }>('/projects/' + projectId + '/versions/' + to)
      .then(v => { if (active) setDestinationProject(v.project); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [projectId, to]);
  useEffect(() => {
    let active = true;
    setDiff(null); setPath(''); setExplanation(''); setError('');
    if (from && from !== destination) void request<Comparison>(base + '?from=' + from + '&to=' + destination)
      .then(d => { if (active) setDiff(d); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [base, from, destination, revision]);
  async function perform(action: () => Promise<void>) {
    setBusy(true); setError('');
    try { await action(); } catch (e) { setError(e instanceof Error ? e.message : String(e)); }
    finally { setBusy(false); }
  }
  async function explain() {
    if (!from) return;
    await perform(async () => {
      const result = await request<string>(base + '/explain', 'POST',
        { revision, from, to: destination, path: path || null, instructions });
      setExplanation(result);
    });
  }
  async function regenerate() {
    if (!from || !path) return;
    await perform(async () => {
      const result = await request<Proposal>(base + '/regenerate', 'POST', { revision, from, path, instructions });
      setProposal(result); setProposals(old => [result, ...old]);
    });
  }
  async function decide(undo: boolean, reject: boolean) {
    if (!proposal) return;
    await perform(async () => {
      await request('/copilot/proposals/' + proposal.id + '/decide', 'POST', { undo, reject });
      const next: Proposal = { ...proposal, status: undo ? 'reverted' : reject ? 'rejected' : 'applied' };
      setProposal(next); setProposals(old => old.map(p => p.id === next.id ? next : p));
      if (!reject) onChanged();
    });
  }
  return <div className="job"><h3>{tr('Assisted version review', 'Confronto assistito delle versioni')}</h3>
    <p>{tr('Choose a starting revision above. Select a second revision and optionally a changed file for AI review.',
      'Scegli una revisione iniziale qui sopra. Seleziona la seconda revisione ed eventualmente un file modificato per il confronto AI.')}</p>
    <label>{tr('Compare to', 'Confronta con')}<select className="ui-input" value={to} disabled={busy} onChange={e => setTo(e.target.value)}>
      <option value="">{tr('Current revision', 'Revisione corrente')} · r{revision}</option>
      {versions.filter(v => v.revision !== from && v.revision !== revision).map(v => <option key={v.revision} value={v.revision}>r{v.revision} · {v.stage}</option>)}
    </select></label>
    {diff && <>
      <p>r{diff.from} · {diff.fromStage} → r{diff.to} · {diff.toStage}</p>
      <p>{tr('Changed files', 'File modificati')} · {diff.files.length}
        {diff.featuresChanged && ' · ' + tr('Feature design changed', 'Disegno modificato')}
        {diff.platformsChanged && ' · ' + tr('Platforms changed', 'Piattaforme modificate')}</p>
      <label>{tr('File for AI review', 'File per il confronto AI')}<select className="ui-input" value={path} disabled={busy}
        onChange={e => { setPath(e.target.value); setExplanation(''); }}>
        <option value="">{tr('Summary only', 'Solo riepilogo')}</option>
        {diff.files.map(f => <option key={f.path} value={f.path}>{f.path} · {f.change}</option>)}
      </select></label>
      {path && <><details open><summary>r{diff.from} · {tr('Starting file', 'File iniziale')}</summary>
        <pre>{starting?.artifacts.find(a => a.path === path)?.content ?? '—'}</pre></details>
        <details open><summary>r{diff.to} · {tr('Comparison file', 'File di confronto')}</summary>
        <pre>{(to ? destinationProject : current)?.artifacts.find(a => a.path === path)?.content ?? '—'}</pre></details></>}
      <p>{tr('AI receives the comparison and the selected file contents.', 'L’AI riceve il confronto e il contenuto del file selezionato.')}</p>
      <label>{tr('Review instructions', 'Istruzioni per il confronto')}<Textarea maxLength={2000} value={instructions}
        onChange={e => setInstructions(e.target.value)}/></label>
      <Button disabled={busy || !instructions.trim()} onClick={() => void explain()}>{tr('Explain comparison', 'Spiega confronto')}</Button>
      <Button variant="secondary" disabled={busy || blocked || !!to || !path || !instructions.trim() || !canRegenerate ||
        !diff.files.some(f => f.path === path && f.change === 'modified')}
        onClick={() => void regenerate()}>{tr('Propose file regeneration', 'Proponi rigenerazione file')}</Button>
      {explanation && <pre>{explanation}</pre>}
    </>}
    {proposals.length > 0 && <label>{tr('Regeneration proposals', 'Proposte di rigenerazione')}
      <select className="ui-input" value={proposal?.id ?? ''} disabled={busy}
        onChange={e => setProposal(proposals.find(p => p.id === e.target.value) ?? null)}>
        {proposals.map(p => <option key={p.id} value={p.id}>{p.path} · r{p.baseRevision} · {p.status}</option>)}
      </select></label>}
    {proposal && <div className="proposal"><strong>{proposal.path} · r{proposal.baseRevision}</strong>
      <details><summary>{tr('Current file', 'File corrente')}</summary><pre>{proposal.before}</pre></details>
      <details open><summary>{tr('Proposed file', 'File proposto')}</summary><pre>{proposal.after}</pre></details>
      <p>{tr('Applying invalidates the affected verification evidence.', 'Applicando si invalidano le evidenze di verifica interessate.')}</p>
      {proposal.status === 'pending' && <>
        <Button disabled={busy || blocked} onClick={() => void decide(false, false)}>{tr('Apply', 'Applica')}</Button>
        <Button variant="secondary" disabled={busy} onClick={() => void decide(false, true)}>{tr('Reject', 'Rifiuta')}</Button>
      </>}
      {proposal.status === 'applied' && <Button variant="secondary" disabled={busy || blocked}
        onClick={() => void decide(true, false)}>{tr('Undo', 'Annulla')}</Button>}
      <small>{proposal.status}</small>
    </div>}
    {error && <p role="alert">{error}</p>}
  </div>;
}
