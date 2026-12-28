import { useCallback, useEffect, useState } from 'react';
import { request, type Feature, type Project, type Stored } from '../lib/api';
import { Button } from './ui/button';
import { Card } from './ui/card';
import { Input } from './ui/input';

type Fork = { id: string; name: string; revision: number; baseRevision: number };
type Choice = 'ours' | 'theirs' | 'base';
type Change = { id: string; base: Feature | null; ours: Feature | null; theirs: Feature | null; merged: Feature | null; conflict: boolean };
type Preview = { targetRevision: number; sourceId: string; sourceRevision: number; changes: Change[];
  orderConflict: boolean; orderChanged: boolean; oursOrder: string[]; theirsOrder: string[];
  platforms?: { base: string[]; ours: string[]; theirs: string[]; merged: string[]; conflict: boolean; changed: boolean } };

export function DesignMergeWorkspace({ project, revision, italian, blocked, onOpen, onChanged }: {
  project: Project; revision: number; italian: boolean; blocked: boolean;
  onOpen: (p: Stored<Project>) => void; onChanged: () => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [forks, setForks] = useState<Fork[]>([]);
  const [name, setName] = useState('');
  const [preview, setPreview] = useState<Preview | null>(null);
  const [choices, setChoices] = useState<Record<string, Choice>>({});
  const [order, setOrder] = useState<'ours' | 'theirs' | ''>('');
  const [platformChoice, setPlatformChoice] = useState<Choice | ''>('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const path = '/projects/' + project.id + '/design';
  const refresh = useCallback(async () => setForks(await request<Fork[]>('/projects/' + project.id + '/design/forks')), [project.id]);
  useEffect(() => {
    setPreview(null); setChoices({}); setOrder(''); setPlatformChoice(''); setError('');
    void refresh().catch(e => setError(String(e.message ?? e)));
  }, [refresh, revision]);
  async function perform(action: () => Promise<void>) {
    setBusy(true); setError('');
    try { await action(); } catch (e) { setError(e instanceof Error ? e.message : String(e)); }
    finally { setBusy(false); }
  }
  return <Card className="panel"><details><summary>{tr('Design forks and merge', 'Rami e merge del disegno')}</summary>
    <p>{tr('Compare feature subtrees with the original design. The project manager resolves concurrent changes.',
      'Confronta i sottoalberi delle funzionalità con il disegno originale. Il capo progetto risolve le modifiche concorrenti.')}</p>
    {error && <p role="alert">{error}</p>}
    <form onSubmit={e => { e.preventDefault(); void perform(async () => {
      await request(path + '/fork', 'POST', { revision, name }); setName(''); await refresh(); onChanged();
    }); }}>
      <label>{tr('Fork name', 'Nome del ramo')}<Input required maxLength={120} value={name} onChange={e => setName(e.target.value)}/></label>
      <Button disabled={busy || blocked || !name.trim()}>{tr('Create design fork', 'Crea ramo del disegno')}</Button>
    </form>
    {forks.map(f => <div className="job" key={f.id}><strong>{f.name}</strong> · r{f.revision} · base r{f.baseRevision}
      <Button variant="ghost" disabled={busy} onClick={() => void perform(async () => onOpen(await request<Stored<Project>>('/projects/' + f.id)))}>{tr('Open', 'Apri')}</Button>
      <Button variant="secondary" disabled={busy || blocked} onClick={() => void perform(async () => {
        const result = await request<Preview>(path + '/merge/preview', 'POST', { sourceId: f.id, sourceRevision: f.revision });
        setPreview(result); setChoices({}); setOrder(''); setPlatformChoice('');
      })}>{tr('Preview design merge', 'Anteprima merge del disegno')}</Button>
    </div>)}
    <Button variant="ghost" disabled={busy} onClick={() => void perform(refresh)}>{tr('Refresh forks', 'Aggiorna rami')}</Button>
    {preview && <section><h3>{tr('Design merge preview', 'Anteprima merge del disegno')}</h3>
      {!preview.changes.length && !preview.orderChanged && !preview.orderConflict && !preview.platforms?.changed && <p>{tr('No incoming changes.', 'Nessuna modifica in arrivo.')}</p>}
      {preview.changes.map(c => <div className="job" key={c.id}><strong>{c.id}</strong> · {c.conflict ? tr('Conflict', 'Conflitto') : tr('Automatic', 'Automatico')}
        {c.conflict ? <>
          {(['base', 'ours', 'theirs'] as const).map(k => <details key={k}><summary>{k}</summary><pre>{JSON.stringify(c[k], null, 2)}</pre></details>)}
          <div className="action-row">{(['ours', 'theirs', 'base'] as const).map(k => <Button key={k}
            variant={choices[c.id] === k ? 'default' : 'secondary'} onClick={() => setChoices(old => ({ ...old, [c.id]: k }))}>{k}</Button>)}</div>
        </> : <details><summary>{tr('Merged feature', 'Funzionalità risultante')}</summary><pre>{JSON.stringify(c.merged, null, 2)}</pre></details>}
      </div>)}
      {preview.platforms?.changed && <div className="job"><strong>{tr('Platforms', 'Piattaforme')}</strong>
        {preview.platforms.conflict ? (['ours', 'theirs', 'base'] as const).map(k =>
          <Button key={k} variant={platformChoice === k ? 'default' : 'secondary'} onClick={() => setPlatformChoice(k)}>
            {k} · {preview.platforms![k].join(', ')}</Button>) :
          <p>{preview.platforms.merged.join(', ')}</p>}
      </div>}
      {preview.orderChanged && !preview.orderConflict && <p>{tr('Incoming feature order', 'Ordine delle funzionalità in arrivo')} · {preview.theirsOrder.join(', ')}</p>}
      {preview.orderConflict && <div className="job"><strong>{tr('Feature order conflict', 'Conflitto nell’ordine')}</strong>
        {(['ours', 'theirs'] as const).map(k => <Button key={k} variant={order === k ? 'default' : 'secondary'}
          onClick={() => setOrder(k)}>{k} · {(k === 'ours' ? preview.oursOrder : preview.theirsOrder).join(', ')}</Button>)}
      </div>}
      <Button disabled={busy || blocked || (!preview.changes.length && !preview.orderChanged && !preview.orderConflict && !preview.platforms?.changed) ||
        (preview.platforms?.conflict && !platformChoice) || preview.changes.some(c => c.conflict && !choices[c.id]) || (preview.orderConflict && !order)}
        onClick={() => {
          if (!window.confirm(tr('Apply the design and require new approval?', 'Applicare il disegno e richiedere una nuova approvazione?'))) return;
          void perform(async () => {
            await request(path + '/merge', 'POST', { revision: preview.targetRevision, sourceId: preview.sourceId,
              sourceRevision: preview.sourceRevision, resolutions: Object.entries(choices).map(([id, choice]) => ({ id, choice })),
              orderChoice: order || null, platformChoice: platformChoice || null });
            setPreview(null); await refresh(); onChanged();
          });
        }}>{tr('Apply design merge', 'Applica merge del disegno')}</Button>
    </section>}
  </details></Card>;
}
