import { useCallback, useEffect, useState } from 'react';
import { request, type Project, type Stored } from '../lib/api';
import { Button } from './ui/button';
import { Card } from './ui/card';
import { Input, Textarea } from './ui/input';

type Fork = { id: string; name: string; revision: number; baseRevision: number };
type FileMerge = { path: string; base: string | null; ours: string | null; theirs: string | null; merged: string | null; conflict: boolean };
type Preview = { targetRevision: number; sourceId: string; sourceRevision: number; files: FileMerge[] };

export function MergeWorkspace({ project, revision, italian, blocked, onOpen, onChanged }: {
  project: Project; revision: number; italian: boolean; blocked: boolean;
  onOpen: (p: Stored<Project>) => void; onChanged: () => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [forks, setForks] = useState<Fork[]>([]);
  const [versions, setVersions] = useState<{ revision: number; stage: string }[]>([]);
  const [base, setBase] = useState(String(revision));
  const [name, setName] = useState('');
  const [source, setSource] = useState('');
  const [preview, setPreview] = useState<Preview | null>(null);
  const [resolutions, setResolutions] = useState<Record<string, string | null>>({});
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const path = '/projects/' + project.id;
  const refresh = useCallback(async () => {
    const [f, v] = await Promise.all([request<Fork[]>('/projects/' + project.id + '/forks'),
      request<{ revision: number; stage: string }[]>('/projects/' + project.id + '/versions')]);
    setForks(f); setVersions(v);
  }, [project.id]);
  useEffect(() => { setBase(String(revision)); setPreview(null); setResolutions({});
    void refresh().catch(e => setError(String(e))); }, [refresh, revision]);
  async function perform(action: () => Promise<void>) {
    setBusy(true); setError('');
    try { await action(); } catch (e) { setError(e instanceof Error ? e.message : String(e)); }
    finally { setBusy(false); }
  }
  async function inspect(f: Fork) {
    const result = await request<Preview>(path + '/merge/preview', 'POST', { sourceId: f.id, sourceRevision: f.revision });
    setPreview(result); setResolutions({});
  }
  return <Card className="panel"><details><summary>{tr('Project forks and merge', 'Rami di progetto e merge')}</summary>
    {error && <p role="alert">{error}</p>}
    <form onSubmit={e => { e.preventDefault(); void perform(async () => {
      await request(path + '/fork', 'POST', { revision: Number(base), name }); setName(''); await refresh(); onChanged();
    }); }}>
      <label>{tr('Base revision', 'Revisione di partenza')}<select className="ui-input" value={base} onChange={e => setBase(e.target.value)}>
        <option value={revision}>r{revision} · current</option>{versions.filter(v => v.revision !== revision && !['Draft', 'DesignReady', 'DesignApproved'].includes(v.stage))
          .map(v => <option key={v.revision} value={v.revision}>r{v.revision} · {v.stage}</option>)}</select></label>
      <label>{tr('Fork name', 'Nome del ramo')}<Input required maxLength={120} value={name} onChange={e => setName(e.target.value)}/></label>
      <Button disabled={busy || blocked || !name.trim()}>{tr('Create fork', 'Crea ramo')}</Button>
    </form>
    {forks.map(f => <div className="job" key={f.id}><strong>{f.name}</strong> · r{f.revision} · base r{f.baseRevision}
      <Button variant="ghost" disabled={busy} onClick={() => void perform(async () => onOpen(await request<Stored<Project>>('/projects/' + f.id)))}>{tr('Open', 'Apri')}</Button>
      <Button variant="secondary" disabled={busy || blocked} onClick={() => void perform(async () => { setSource(f.id); await inspect(f); })}>{tr('Preview merge', 'Anteprima merge')}</Button>
    </div>)}
    <Button variant="ghost" disabled={busy} onClick={() => void perform(refresh)}>{tr('Refresh forks', 'Aggiorna rami')}</Button>
    {preview && <div><h3>{tr('Merge preview', 'Anteprima merge')}</h3>
      {!preview.files.length && <p>{tr('No incoming changes.', 'Nessuna modifica in arrivo.')}</p>}
      {preview.files.map(f => <div className="job" key={f.path}><strong>{f.path}</strong> · {f.conflict ? 'conflict' : 'auto'}
        {f.conflict ? <>
          {(['base', 'ours', 'theirs'] as const).map(k => <details key={k}><summary>{k}</summary><pre>{f[k] ?? '(deleted)'}</pre></details>)}
          <div className="action-row">{(['ours', 'theirs', 'base'] as const).map(k =>
            <Button key={k} variant="secondary" onClick={() => setResolutions(old => ({ ...old, [f.path]: f[k] }))}>{k}</Button>)}
            <Button variant="ghost" onClick={() => setResolutions(old => ({ ...old, [f.path]: null }))}>{tr('Delete', 'Elimina')}</Button></div>
          <label>{tr('Resolved content', 'Contenuto risolto')}<Textarea value={resolutions[f.path] ?? ''} onChange={e => setResolutions(old => ({ ...old, [f.path]: e.target.value }))}/></label>
          {Object.hasOwn(resolutions, f.path) && <p>{tr('Resolution selected', 'Risoluzione selezionata')}</p>}
        </> : <details><summary>{tr('Merged content', 'Contenuto unito')}</summary><pre>{f.merged ?? '(deleted)'}</pre></details>}
      </div>)}
      <Button disabled={busy || blocked || !preview.files.length || preview.files.some(f => f.conflict && !Object.hasOwn(resolutions, f.path))}
        onClick={() => {
          if (!window.confirm(tr('Apply the merge and invalidate affected verification?', 'Applicare il merge e invalidare le verifiche interessate?'))) return;
          void perform(async () => {
            await request(path + '/merge', 'POST', { revision: preview.targetRevision, sourceId: source, sourceRevision: preview.sourceRevision,
              resolutions: Object.entries(resolutions).map(([path, content]) => ({ path, content })) });
            setPreview(null); setResolutions({}); onChanged(); await refresh();
          });
        }}>{tr('Apply merge', 'Applica merge')}</Button>
    </div>}
  </details></Card>;
}
