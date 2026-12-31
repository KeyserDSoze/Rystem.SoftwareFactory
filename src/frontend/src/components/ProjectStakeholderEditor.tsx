import { useCallback, useEffect, useState } from 'react';
import { request, type StakeholderPersona, type Stored } from '../lib/api';
import { Button } from './ui/button';
import { Input, Textarea } from './ui/input';

type Stakeholders = { personas: StakeholderPersona[] };
type Draft = Omit<StakeholderPersona, 'goals' | 'constraints'> & { goals: string; constraints: string };
const toDraft = (p: StakeholderPersona): Draft => ({ ...p, goals: p.goals.join('\n'), constraints: p.constraints.join('\n') });
const toValue = (p: Draft): StakeholderPersona => ({
  id: p.id.trim(), name: p.name.trim(), role: p.role.trim(),
  goals: p.goals.split('\n').map(s => s.trim()).filter(Boolean),
  constraints: p.constraints.split('\n').map(s => s.trim()).filter(Boolean)
});

export function ProjectStakeholderEditor({ projectId, italian }: { projectId: string; italian: boolean }) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [saved, setSaved] = useState<Stored<Stakeholders> | null>(null);
  const [draft, setDraft] = useState<Draft[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const path = '/projects/' + projectId + '/stakeholders';
  const dirty = saved !== null && JSON.stringify(draft.map(toValue)) !== JSON.stringify(saved.value.personas);
  const accept = useCallback((result: Stored<Stakeholders>) => {
    if (!Array.isArray(result?.value?.personas)) throw new Error('Invalid stakeholder response.');
    setSaved(result); setDraft(result.value.personas.map(toDraft));
  }, []);
  const load = useCallback(async () => { accept(await request<Stored<Stakeholders>>(path)); }, [path, accept]);
  useEffect(() => {
    let active = true;
    setSaved(null); setDraft([]); setError(''); setNotice('');
    void request<Stored<Stakeholders>>(path).then(r => { if (active) accept(r); })
      .catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [path, accept]);
  useEffect(() => {
    const changed = (event: Event) => {
      if ((event as CustomEvent<string>).detail !== projectId) return;
      if (dirty) setNotice(italian ? 'Stakeholder aggiornati in Copilot. La bozza è conservata. Ricarica per vedere le modifiche.' :
        'Stakeholders changed in Copilot. Your draft is preserved. Reload to review the changes.');
      else void load().catch(e => setError(String(e.message ?? e)));
    };
    window.addEventListener('factory-stakeholders-changed', changed);
    return () => window.removeEventListener('factory-stakeholders-changed', changed);
  }, [projectId, dirty, load, italian]);
  const update = (index: number, patch: Partial<Draft>) => setDraft(old => old.map((p, i) => i === index ? { ...p, ...patch } : p));
  const perform = async (action: () => Promise<void>) => {
    setBusy(true); setError(''); setNotice('');
    try { await action(); } catch (e) { setError(e instanceof Error ? e.message : 'Request failed'); }
    finally { setBusy(false); }
  };
  return <details className="job"><summary>{tr('Project stakeholders', 'Stakeholder del progetto')}</summary>
    <p>{tr('Describe fictional user roles, their goals and constraints. These personas enter the next AI work step. Avoid personal data and secrets.',
      'Descrivi ruoli utente fittizi, obiettivi e vincoli. Le persona entrano nel prossimo passo AI. Evita dati personali e segreti.')}</p>
    {draft.map((p, i) => <div className="team-card" key={i}>
      <label>{tr('ID (lowercase slug)', 'ID (slug minuscolo)')}<Input maxLength={64} value={p.id} onChange={e => update(i, { id: e.target.value })}/></label>
      <label>{tr('Name', 'Nome')}<Input maxLength={120} value={p.name} onChange={e => update(i, { name: e.target.value })}/></label>
      <label>{tr('Role', 'Ruolo')}<Input maxLength={240} value={p.role} onChange={e => update(i, { role: e.target.value })}/></label>
      <label>{tr('Goals, one per line', 'Obiettivi, uno per riga')}<Textarea value={p.goals} onChange={e => update(i, { goals: e.target.value })}/></label>
      <label>{tr('Constraints, one per line', 'Vincoli, uno per riga')}<Textarea value={p.constraints} onChange={e => update(i, { constraints: e.target.value })}/></label>
      <Button variant="secondary" size="sm" disabled={busy} onClick={() => setDraft(old => old.filter((_, n) => n !== i))}>{tr('Remove persona', 'Rimuovi persona')}</Button>
    </div>)}
    <div className="action-row">
      <Button variant="secondary" disabled={busy || !saved || draft.length >= 12} onClick={() => setDraft(old => [...old, {
        id: 'persona-' + crypto.randomUUID().slice(0, 8), name: '', role: '', goals: '', constraints: ''
      }])}>{tr('Add persona', 'Aggiungi persona')}</Button>
      <Button disabled={busy || !saved || !dirty} onClick={() => void perform(async () => {
        if (!saved) return;
        const result = await request<Stored<Stakeholders>>(path, 'PUT', { revision: saved.revision, personas: draft.map(toValue) });
        accept(result); setNotice(tr('Stakeholders saved.', 'Stakeholder salvati.'));
      })}>{tr('Save stakeholders', 'Salva stakeholder')}</Button>
      <Button variant="secondary" disabled={busy} onClick={() => {
        if (dirty && !window.confirm(tr('Discard the unsaved draft?', 'Scartare la bozza non salvata?'))) return;
        void perform(load);
      }}>{tr('Reload stakeholders', 'Ricarica stakeholder')}</Button>
    </div>
    {notice && <p role="status">{notice}</p>}{error && <p role="alert" className="alert error">{error}</p>}
  </details>;
}
