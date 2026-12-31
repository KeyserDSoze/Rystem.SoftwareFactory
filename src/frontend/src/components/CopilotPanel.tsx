import type { AnnotationAnchor } from './ArtifactReview';
import { useEffect, useState, type FormEvent } from 'react';
import { request, streamCopilot, type Feature, type Project, type StakeholderPersona, type Stored } from '../lib/api';
import { Button } from './ui/button';
import { CopilotVoice } from './CopilotVoice';
import { Textarea } from './ui/input';

type Context = { page: string; projectId: string | null; artifactPath: string | null };
type Message = { role: string; text: string; tools: string[]; proposalId?: string | null };
type Session = { id: string; messages: Message[]; updatedAt: string };
type Proposal = { id: string; description: string; status: string; beforeStage: string; afterStage: string;
  beforeFeatures: Feature[]; afterFeatures: Feature[]; beforePlatforms?: string[]; afterPlatforms?: string[]; changes: { path: string; before: string | null; after: string }[] };
type TeamSelectionProposal = { id: string; projectId: string; status: string; baseRevision: number;
  before: { presetIds: Record<string, string> }; after: { presetIds: Record<string, string> } };
type AnnotationProposal = { id: string; projectId: string; status: string; anchor: AnnotationAnchor; body: string;
  action?: string; beforeStatus?: string | null; afterStatus?: string | null; tag?: string | null;
  changes?: { threadId: string; anchor: AnnotationAnchor; tag: string; before: string; after: string }[] | null };
type StakeholderProposal = { id: string; projectId: string; status: string; baseRevision: number;
  before: { personas: StakeholderPersona[] }; after: { personas: StakeholderPersona[] } };
type DecisionProposal = { id: string; projectId: string; status: string; topic: string; decision: string; reason: string };
type GuidanceProposal = { id: string; projectId: string; status: string; baseRevision: number;
  before: { text: string }; after: { text: string } };
type AutopilotPreferencesProposal = { id: string; projectId: string; status: string; baseRevision: number;
  before: Record<string, unknown>; after: Record<string, unknown> };
type TeamProposal = { id: string; status: string; beforeRoles: unknown[]; afterRoles: unknown[];
  beforeSquads: unknown[]; afterSquads: unknown[]; beforeRoutes?: unknown; afterRoutes?: unknown;
  beforePresets?: unknown; afterPresets?: unknown; beforeDefaults?: unknown; afterDefaults?: unknown };
function teamChanges(team: TeamProposal) {
  const fields = ['Roles', 'Squads', 'Routes', 'Presets', 'Defaults'] as const;
  const changes: Record<string, { before: unknown; after: unknown }> = {};
  for (const field of fields) {
    const before = team[('before' + field) as keyof TeamProposal];
    const after = team[('after' + field) as keyof TeamProposal];
    if (JSON.stringify(before) !== JSON.stringify(after)) changes[field.toLowerCase()] = { before, after };
  }
  return changes;
}
export type Tool = { id: string; scope: string; description: string; arguments: string; proposes: boolean };
type Preferences = { disabled: string[] };

export function CopilotPanel({ context, connected, italian, onClose, onProject, onSettings }: {
  context: Context; connected: boolean; italian: boolean; onClose: () => void; onProject: (p: Stored<Project>) => void; onSettings: () => void;
}) {
  const [sessions, setSessions] = useState<Session[]>([]);
  const [session, setSession] = useState<Session | null>(null);
  const [proposals, setProposals] = useState<Proposal[]>([]);
  const [selectionProposals, setSelectionProposals] = useState<TeamSelectionProposal[]>([]);
  const [annotationProposals, setAnnotationProposals] = useState<AnnotationProposal[]>([]);
  const [stakeholderProposals, setStakeholderProposals] = useState<StakeholderProposal[]>([]);
  const [decisionProposals, setDecisionProposals] = useState<DecisionProposal[]>([]);
  const [guidanceProposals, setGuidanceProposals] = useState<GuidanceProposal[]>([]);
  const [pilotProposals, setPilotProposals] = useState<AutopilotPreferencesProposal[]>([]);
  const [teams, setTeams] = useState<TeamProposal[]>([]);
  const [suggestions, setSuggestions] = useState<string[]>([]);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [streamAvailable, setStreamAvailable] = useState(false);
  const [streaming, setStreaming] = useState(false);
  const [delta, setDelta] = useState('');
  const [reload, setReload] = useState(0);
  const { page, projectId, artifactPath } = context;
  const tr = (en: string, it: string) => italian ? it : en;
  const decisionLabels: Record<string, string> = { accepted: tr('accepted', 'accettata'), rejected: tr('rejected', 'rifiutata'),
    open: tr('open', 'aperta'), pending: tr('pending', 'in attesa'), applied: tr('applied', 'applicata'),
    reverted: tr('reverted', 'annullata') };
  const decisionLabel = (value: string) => decisionLabels[value] ?? value;
  useEffect(() => {
    let active = true;
    setSession(null); setSessions([]); setProposals([]); setSelectionProposals([]); setAnnotationProposals([]); setStakeholderProposals([]); setGuidanceProposals([]); setPilotProposals([]); setDecisionProposals([]); setTeams([]); setError(''); setMessage('');
    if (connected) {
      void request<boolean>('/copilot/stream-available').then(x => { if (active) setStreamAvailable(x === true); }).catch(() => {});
      void request<{ suggestionsEn?: string[]; suggestionsIt?: string[] }>('/copilot/pages/' + page)
        .then(p => { if (active) setSuggestions((italian ? p.suggestionsIt : p.suggestionsEn) ?? []); }).catch(() => {});
      const query = new URLSearchParams({ page, ...(projectId ? { projectId } : {}) });
      void request<Session[]>('/copilot/sessions?' + query).then(s => {
        if (active) { setSessions(s); setSession(s[0] ?? null); }
      }).catch(e => { if (active) setError(String(e.message ?? e)); });
    }
    return () => { active = false; };
  }, [page, projectId, connected, reload, italian]);
  useEffect(() => {
    let active = true;
    if (connected && projectId) void request<Proposal[]>('/projects/' + projectId + '/proposals')
      .then(p => { if (active) setProposals(p); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    if (connected && projectId) void request<TeamSelectionProposal[]>('/projects/' + projectId + '/team-selection-proposals')
      .then(p => { if (active) setSelectionProposals(p); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    if (connected && projectId) void request<AnnotationProposal[]>('/projects/' + projectId + '/annotation-proposals')
      .then(p => { if (active) setAnnotationProposals(p); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    if (connected && projectId) void request<StakeholderProposal[]>('/projects/' + projectId + '/stakeholder-proposals')
      .then(p => { if (active) setStakeholderProposals(p); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    if (connected && projectId) void request<DecisionProposal[]>('/projects/' + projectId + '/decision-proposals')
      .then(p => { if (active) setDecisionProposals(p); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    if (connected && projectId) void request<GuidanceProposal[]>('/projects/' + projectId + '/guidance-proposals')
      .then(p => { if (active) setGuidanceProposals(p); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    if (connected && projectId) void request<AutopilotPreferencesProposal[]>('/projects/' + projectId + '/autopilot-preferences-proposals')
      .then(p => { if (active && Array.isArray(p)) setPilotProposals(p); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    if (connected && (page === 'settings' || page === 'teams')) void request<TeamProposal[]>('/copilot/team-proposals')
      .then(p => { if (active) setTeams(p); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [connected, page, projectId, session]);
  const send = async (e: FormEvent) => {
    e.preventDefault();
    if (!message.trim() || busy) return;
    setBusy(true); setError('');
    try {
      const body = { context, sessionId: session?.id ?? null, message };
      setDelta('');
      const result = streaming && streamAvailable ? await streamCopilot<Session>(body, text => setDelta(old => old + text)) :
        await request<Stored<Session>>('/copilot/turn', 'POST', body);
      setSession(result.value); setSessions(old => [result.value, ...old.filter(s => s.id !== result.value.id)]); setMessage('');
    } catch (e) { setError(e instanceof Error ? e.message : 'Copilot request failed.'); }
    finally { setBusy(false); setDelta(''); }
  };
  const decide = async (id: string, undo: boolean, reject: boolean) => {
    setBusy(true); setError('');
    try {
      const result = await request<Stored<Project>>('/copilot/proposals/' + id + '/decide', 'POST', { undo, reject });
      onProject(result);
      if (projectId) setProposals(await request<Proposal[]>('/projects/' + projectId + '/proposals'));
    } catch (e) { setError(e instanceof Error ? e.message : 'Decision failed.'); }
    finally { setBusy(false); }
  };
  const decideSelection = async (id: string, undo: boolean, reject: boolean) => {
    setBusy(true); setError('');
    try {
      await request('/copilot/team-selection-proposals/' + id + '/decide', 'POST', { undo, reject });
      if (projectId) {
        setSelectionProposals(await request<TeamSelectionProposal[]>('/projects/' + projectId + '/team-selection-proposals'));
        if (!reject) window.dispatchEvent(new CustomEvent('factory-team-selection-changed', { detail: projectId }));
      }
    } catch (e) { setError(e instanceof Error ? e.message : 'Decision failed.'); }
    finally { setBusy(false); }
  };
  const decideAnnotation = async (id: string, undo: boolean, reject: boolean) => {
    setBusy(true); setError('');
    try {
      await request('/copilot/annotation-proposals/' + id + '/decide', 'POST', { undo, reject });
      if (projectId) {
        setAnnotationProposals(await request<AnnotationProposal[]>('/projects/' + projectId + '/annotation-proposals'));
        if (!reject) window.dispatchEvent(new CustomEvent('factory-annotations-changed', { detail: projectId }));
      }
    } catch (e) { setError(e instanceof Error ? e.message : 'Decision failed.'); }
    finally { setBusy(false); }
  };
  const decideStakeholders = async (id: string, undo: boolean, reject: boolean) => {
    setBusy(true); setError('');
    try {
      await request('/copilot/stakeholder-proposals/' + id + '/decide', 'POST', { undo, reject });
      if (projectId) {
        setStakeholderProposals(await request<StakeholderProposal[]>('/projects/' + projectId + '/stakeholder-proposals'));
        if (!reject) window.dispatchEvent(new CustomEvent('factory-stakeholders-changed', { detail: projectId }));
      }
    } catch (e) { setError(e instanceof Error ? e.message : 'Decision failed.'); }
    finally { setBusy(false); }
  };
  const decideProjectDecision = async (id: string, undo: boolean, reject: boolean) => {
    setBusy(true); setError('');
    try {
      await request('/copilot/decision-proposals/' + id + '/decide', 'POST', { undo, reject });
      if (projectId) {
        setDecisionProposals(await request<DecisionProposal[]>('/projects/' + projectId + '/decision-proposals'));
        if (!reject) window.dispatchEvent(new CustomEvent('factory-decisions-changed', { detail: projectId }));
      }
    } catch (e) { setError(e instanceof Error ? e.message : 'Decision failed.'); }
    finally { setBusy(false); }
  };
  const decideGuidance = async (id: string, undo: boolean, reject: boolean) => {
    setBusy(true); setError('');
    try {
      await request('/copilot/guidance-proposals/' + id + '/decide', 'POST', { undo, reject });
      if (projectId) {
        setGuidanceProposals(await request<GuidanceProposal[]>('/projects/' + projectId + '/guidance-proposals'));
        if (!reject) window.dispatchEvent(new CustomEvent('factory-guidance-changed', { detail: projectId }));
      }
    } catch (e) { setError(e instanceof Error ? e.message : 'Decision failed.'); }
    finally { setBusy(false); }
  };
  const decidePilot = async (id: string, undo: boolean, reject: boolean) => {
    setBusy(true); setError('');
    try {
      await request('/copilot/autopilot-preferences-proposals/' + id + '/decide', 'POST', { undo, reject });
      if (projectId) {
        setPilotProposals(await request<AutopilotPreferencesProposal[]>('/projects/' + projectId + '/autopilot-preferences-proposals'));
        if (!reject) window.dispatchEvent(new CustomEvent('factory-autopilot-preferences-changed', { detail: projectId }));
      }
    } catch (e) { setError(e instanceof Error ? e.message : 'Decision failed.'); }
    finally { setBusy(false); }
  };
  const decideTeam = async (id: string, undo: boolean, reject: boolean) => {
    setBusy(true); setError('');
    try {
      await request('/copilot/team-proposals/' + id + '/decide', 'POST', { undo, reject });
      onSettings();
      setTeams(await request<TeamProposal[]>('/copilot/team-proposals'));
    } catch (e) { setError(e instanceof Error ? e.message : 'Decision failed.'); }
    finally { setBusy(false); }
  };
  return <aside className="copilot-panel" aria-label="Copilot">
    <div className="copilot-head"><div><strong>Copilot</strong><small>{tr('Context', 'Contesto')} · {page}{artifactPath ? ' · ' + artifactPath : ''}</small></div>
      <Button variant="ghost" size="sm" onClick={onClose} aria-label="Close Copilot">×</Button></div>
    {!connected ? <p>{tr('Connect to the API in Settings first.', 'Connettiti prima alle API nelle impostazioni.')}</p> : <>
      <div className="copilot-controls"><Button variant="secondary" size="sm" disabled={busy} onClick={() => { setSession(null); setMessage(''); }}>
        {tr('New conversation', 'Nuova conversazione')}</Button>
        {sessions.length > 0 && <select className="ui-input" aria-label="Conversation" value={session?.id ?? ''} disabled={busy}
          onChange={e => setSession(sessions.find(s => s.id === e.target.value) ?? null)}>
          <option value="">{tr('New conversation', 'Nuova conversazione')}</option>
          {sessions.map(s => <option key={s.id} value={s.id}>{new Date(s.updatedAt).toLocaleString()}</option>)}
        </select>}</div>
      <div className="copilot-messages" aria-live="polite">
        {!session && <><p>{tr('Ask about this page, or request a proposal.', 'Chiedi informazioni sulla pagina o una proposta.')}</p>
          {suggestions.map(s => <Button key={s} variant="ghost" size="sm" onClick={() => setMessage(s)}>{s}</Button>)}</>}
        {session?.messages.map((m, index) => {
          const proposal = proposals.find(p => p.id === m.proposalId);
          const team = teams.find(p => p.id === m.proposalId);
          const selection = selectionProposals.find(p => p.id === m.proposalId);
          const annotation = annotationProposals.find(p => p.id === m.proposalId);
          const stakeholders = stakeholderProposals.find(p => p.id === m.proposalId);
          const decision = decisionProposals.find(p => p.id === m.proposalId);
          const guidance = guidanceProposals.find(p => p.id === m.proposalId);
          const pilot = pilotProposals.find(p => p.id === m.proposalId);
          return <div key={index} className={'copilot-message ' + m.role}><small>{m.role === 'user' ? tr('You', 'Tu') : 'Copilot'}</small>
            <p>{m.text}</p>{m.tools.length > 0 && <small>{tr('Tools', 'Strumenti')} · {m.tools.join(', ')}</small>}
            {proposal && <div className="proposal"><strong>{proposal.description}</strong><p>{proposal.beforeStage} → {proposal.afterStage}</p>
              <details><summary>{tr('Preview changes', 'Anteprima modifiche')}</summary>
                {proposal.changes.length ? proposal.changes.map(change => <div key={change.path}>
                  <strong>{change.path}</strong>
                  {change.before !== null && <><p>{tr('Before', 'Prima')}</p><pre>{change.before}</pre></>}
                  <p>{tr('After', 'Dopo')}</p><pre>{change.after}</pre>
                </div>) : <pre>{JSON.stringify(
                  { before: { features: proposal.beforeFeatures, platforms: proposal.beforePlatforms }, after: { features: proposal.afterFeatures, platforms: proposal.afterPlatforms } }, null, 2)}</pre>}</details>
              <div className="action-row">{proposal.status === 'pending' && <>
                <Button size="sm" disabled={busy} onClick={() => void decide(proposal.id, false, false)}>{tr('Apply', 'Applica')}</Button>
                <Button variant="secondary" size="sm" disabled={busy} onClick={() => void decide(proposal.id, false, true)}>{tr('Reject', 'Rifiuta')}</Button>
              </>}{proposal.status === 'applied' && <Button variant="secondary" size="sm" disabled={busy}
                onClick={() => void decide(proposal.id, true, false)}>{tr('Undo', 'Annulla')}</Button>}
                <small>{proposal.status}</small></div></div>}
            {selection && <div className="proposal"><strong>{tr('Update project team presets', 'Aggiorna preset delle squadre')}</strong>
              <details><summary>{tr('Preview changes', 'Anteprima modifiche')}</summary>
                <p>{tr('Before', 'Prima')}</p><pre>{JSON.stringify(selection.before.presetIds, null, 2)}</pre>
                <p>{tr('After', 'Dopo')}</p><pre>{JSON.stringify(selection.after.presetIds, null, 2)}</pre></details>
              <div className="action-row">{selection.status === 'pending' && <>
                <Button size="sm" disabled={busy} onClick={() => void decideSelection(selection.id, false, false)}>{tr('Apply', 'Applica')}</Button>
                <Button variant="secondary" size="sm" disabled={busy} onClick={() => void decideSelection(selection.id, false, true)}>{tr('Reject', 'Rifiuta')}</Button>
              </>}{selection.status === 'applied' && <Button variant="secondary" size="sm" disabled={busy}
                onClick={() => void decideSelection(selection.id, true, false)}>{tr('Undo', 'Annulla')}</Button>}<small>{selection.status}</small></div>
            </div>}
            {annotation && <div className="proposal"><strong>{annotation.action === 'batch-status' ? tr('Update review statuses', 'Aggiorna stati revisione') :
                annotation.action === 'status' ? tr('Update review status', 'Aggiorna stato revisione') :
                tr('Add artifact review comment', 'Aggiungi commento di revisione')}</strong>
              {annotation.action === 'batch-status' ? <details open><summary>{tr('Review changes', 'Rivedi modifiche')} · {annotation.changes?.length}</summary>
                {annotation.changes?.map(c => <div key={c.threadId}><p>{c.anchor.path} · {c.tag} · {c.before} → {c.after}</p>
                  <pre>{c.anchor.quote}</pre></div>)}</details> : <>
                <p>{annotation.anchor.path} · {annotation.anchor.start}</p><pre>{annotation.anchor.quote}</pre>
                {annotation.action === 'status' ? <p>{annotation.beforeStatus} → {annotation.afterStatus}</p> : <p>{annotation.tag} · {annotation.body}</p>}
              </>}
              <div className="action-row">{annotation.status === 'pending' && <>
                <Button size="sm" disabled={busy} onClick={() => void decideAnnotation(annotation.id, false, false)}>{tr('Apply', 'Applica')}</Button>
                <Button variant="secondary" size="sm" disabled={busy} onClick={() => void decideAnnotation(annotation.id, false, true)}>{tr('Reject', 'Rifiuta')}</Button>
              </>}{annotation.status === 'applied' && <Button variant="secondary" size="sm" disabled={busy}
                onClick={() => void decideAnnotation(annotation.id, true, false)}>{tr('Undo', 'Annulla')}</Button>}<small>{annotation.status}</small></div>
            </div>}
            {stakeholders && <div className="proposal"><strong>{tr('Update project stakeholders', 'Aggiorna stakeholder del progetto')}</strong>
              <details><summary>{tr('Preview changes', 'Anteprima modifiche')}</summary>
                <p>{tr('Before', 'Prima')}</p><pre>{JSON.stringify(stakeholders.before.personas, null, 2)}</pre>
                <p>{tr('After', 'Dopo')}</p><pre>{JSON.stringify(stakeholders.after.personas, null, 2)}</pre></details>
              <div className="action-row">{stakeholders.status === 'pending' && <>
                <Button size="sm" disabled={busy} onClick={() => void decideStakeholders(stakeholders.id, false, false)}>{tr('Apply', 'Applica')}</Button>
                <Button variant="secondary" size="sm" disabled={busy} onClick={() => void decideStakeholders(stakeholders.id, false, true)}>{tr('Reject', 'Rifiuta')}</Button>
              </>}{stakeholders.status === 'applied' && <Button variant="secondary" size="sm" disabled={busy}
                onClick={() => void decideStakeholders(stakeholders.id, true, false)}>{tr('Undo', 'Annulla')}</Button>}<small>{stakeholders.status}</small></div>
            </div>}
            {decision && <div className="proposal"><strong>{tr('Record project decision', 'Memorizza decisione del progetto')}</strong>
              <p>{decision.topic} · {decisionLabel(decision.decision)}</p><pre>{decision.reason}</pre>
              <div className="action-row">{decision.status === 'pending' && <>
                <Button size="sm" disabled={busy} onClick={() => void decideProjectDecision(decision.id, false, false)}>{tr('Apply', 'Applica')}</Button>
                <Button variant="secondary" size="sm" disabled={busy} onClick={() => void decideProjectDecision(decision.id, false, true)}>{tr('Reject', 'Rifiuta')}</Button>
              </>}{decision.status === 'applied' && <Button variant="secondary" size="sm" disabled={busy}
                onClick={() => void decideProjectDecision(decision.id, true, false)}>{tr('Undo', 'Annulla')}</Button>}<small>{decisionLabel(decision.status)}</small></div>
            </div>}
            {guidance && <div className="proposal"><strong>{tr('Update project guidance', 'Aggiorna guida del progetto')}</strong>
              <details><summary>{tr('Preview changes', 'Anteprima modifiche')}</summary>
                <p>{tr('Before', 'Prima')}</p><pre>{guidance.before.text || '—'}</pre>
                <p>{tr('After', 'Dopo')}</p><pre>{guidance.after.text || '—'}</pre></details>
              <div className="action-row">{guidance.status === 'pending' && <>
                <Button size="sm" disabled={busy} onClick={() => void decideGuidance(guidance.id, false, false)}>{tr('Apply', 'Applica')}</Button>
                <Button variant="secondary" size="sm" disabled={busy} onClick={() => void decideGuidance(guidance.id, false, true)}>{tr('Reject', 'Rifiuta')}</Button>
              </>}{guidance.status === 'applied' && <Button variant="secondary" size="sm" disabled={busy}
                onClick={() => void decideGuidance(guidance.id, true, false)}>{tr('Undo', 'Annulla')}</Button>}<small>{guidance.status}</small></div>
            </div>}
            {pilot && <div className="proposal"><strong>{tr('Update autopilot defaults', 'Aggiorna preferenze Autopilot')}</strong>
              <details><summary>{tr('Preview changes', 'Anteprima modifiche')}</summary>
                <p>{tr('Before', 'Prima')}</p><pre>{JSON.stringify(pilot.before, null, 2)}</pre>
                <p>{tr('After', 'Dopo')}</p><pre>{JSON.stringify(pilot.after, null, 2)}</pre></details>
              <div className="action-row">{pilot.status === 'pending' && <>
                <Button size="sm" disabled={busy} onClick={() => void decidePilot(pilot.id, false, false)}>{tr('Apply', 'Applica')}</Button>
                <Button variant="secondary" size="sm" disabled={busy} onClick={() => void decidePilot(pilot.id, false, true)}>{tr('Reject', 'Rifiuta')}</Button>
              </>}{pilot.status === 'applied' && <Button variant="secondary" size="sm" disabled={busy}
                onClick={() => void decidePilot(pilot.id, true, false)}>{tr('Undo', 'Annulla')}</Button>}<small>{decisionLabel(pilot.status)}</small></div>
            </div>}
            {team && <div className="proposal"><strong>{tr('Update team settings', 'Aggiorna impostazioni del team')}</strong>
              <details><summary>{tr('Preview changes', 'Anteprima modifiche')}</summary><pre>{JSON.stringify(teamChanges(team), null, 2)}</pre></details>
              <div className="action-row">{team.status === 'pending' && <>
                <Button size="sm" disabled={busy} onClick={() => void decideTeam(team.id, false, false)}>{tr('Apply', 'Applica')}</Button>
                <Button variant="secondary" size="sm" disabled={busy} onClick={() => void decideTeam(team.id, false, true)}>{tr('Reject', 'Rifiuta')}</Button>
              </>}{team.status === 'applied' && <Button variant="secondary" size="sm" disabled={busy}
                onClick={() => void decideTeam(team.id, true, false)}>{tr('Undo', 'Annulla')}</Button>}<small>{team.status}</small></div>
            </div>}
          </div>;
        })}
      </div>
      {busy && delta && <div className="copilot-message assistant" role="status">{delta}</div>}
      {streamAvailable && <label className="check-label"><input type="checkbox" checked={streaming} disabled={busy}
        onChange={e => setStreaming(e.target.checked)}/>{tr('Stream replies', 'Risposte in streaming')}</label>}
      {error && <div className="alert error" role="alert">{error}<Button variant="ghost" size="sm" onClick={() => setReload(x => x + 1)}>↻</Button></div>}
      <form className="copilot-form" onSubmit={e => void send(e)}>
        <Textarea aria-label="Copilot message" maxLength={8000} value={message} onChange={e => setMessage(e.target.value)}
          placeholder={tr('Ask Copilot…', 'Chiedi a Copilot…')} required/>
        <CopilotVoice italian={italian} disabled={busy} onTranscript={text => setMessage(old => (old.trimEnd() + ' ' + text).trim().slice(0, 8000))}
          reply={session?.messages.filter(m => m.role !== 'user').at(-1)?.text ?? ''}/>
        <Button disabled={busy || !message.trim()}>{busy ? '…' : tr('Send', 'Invia')}</Button>
      </form>
    </>}
  </aside>;
}

export function CopilotTools({ connected, italian, onSaved }: { connected: boolean; italian: boolean; onSaved: () => void }) {
  const [tools, setTools] = useState<Tool[]>([]);
  const [prefs, setPrefs] = useState<Stored<Preferences> | null>(null);
  const [status, setStatus] = useState('');
  useEffect(() => {
    if (!connected) { setPrefs(null); return; }
    void Promise.all([request<Tool[]>('/copilot/tools'), request<Stored<Preferences>>('/copilot/preferences')])
      .then(([t, p]) => { setTools(t); setPrefs(p); }).catch(e => setStatus(String(e.message ?? e)));
  }, [connected]);
  const save = async () => {
    if (!prefs) return;
    try {
      setPrefs(await request<Stored<Preferences>>('/copilot/preferences', 'PUT', prefs));
      onSaved();
      setStatus(italian ? 'Salvato' : 'Saved');
    } catch (e) { setStatus(e instanceof Error ? e.message : 'Save failed.'); }
  };
  return <section className="ui-card panel"><h2>Copilot · {italian ? 'Strumenti' : 'Tools'}</h2>
    <p>{italian ? 'Abilita gli strumenti disponibili al Copilot. Le modifiche richiedono approvazione.' :
      'Enable tools for Copilot. Changes require approval.'}</p>
    {prefs && tools.map(t => <label className="tool-setting" key={t.id}>
      <input type="checkbox" checked={!prefs.value.disabled.includes(t.id)} onChange={e => {
        const disabled = new Set(prefs.value.disabled);
        if (e.target.checked) disabled.delete(t.id); else disabled.add(t.id);
        setPrefs({ ...prefs, value: { disabled: [...disabled] } });
      }}/><span><strong>{t.id} · {t.scope}</strong><small>{t.description}{t.proposes ? ' · approval' : ''}</small></span>
    </label>)}
    <Button disabled={!prefs} onClick={() => void save()}>{italian ? 'Salva strumenti' : 'Save tools'}</Button>
    {status && <p role="status">{status}</p>}
  </section>;
}
