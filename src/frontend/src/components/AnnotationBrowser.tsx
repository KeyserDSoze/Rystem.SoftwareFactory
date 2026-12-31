import { useEffect, useState } from 'react';
import { request, type Stored } from '../lib/api';
import { Button } from './ui/button';
import { Input } from './ui/input';
import type { AnnotationThread } from './ArtifactReview';

type Page = { items: Stored<AnnotationThread>[]; total: number; nextOffset: number | null; statusCounts: Record<string, number> };
type Filter = { path: string; status: string; tag: string; offset: number };
const initial: Filter = { path: '', status: 'any', tag: '', offset: 0 };

export function AnnotationBrowser({ projectId, paths, italian, onArtifact }: {
  projectId: string; paths: string[]; italian: boolean; onArtifact: (path: string) => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const labels: Record<string, string> = { any: tr('Any', 'Tutti'), pending: tr('Pending', 'In attesa'),
    open: tr('Open', 'Aperte'), later: tr('Later', 'Più tardi'), handled: tr('Handled', 'Gestite'), dismissed: tr('Dismissed', 'Scartate') };
  const [open, setOpen] = useState(false);
  const [draft, setDraft] = useState(initial);
  const [filter, setFilter] = useState(initial);
  const [page, setPage] = useState<Page | null>(null);
  const [selected, setSelected] = useState<Record<string, number>>({});
  const [target, setTarget] = useState('handled');
  const [version, setVersion] = useState(0);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const endpoint = '/projects/' + projectId + '/annotations';
  useEffect(() => {
    if (!open) return;
    let active = true;
    const query = new URLSearchParams(Object.entries(filter).map(([k, v]) => [k, String(v)]));
    setPage(null); setError('');
    void request<Page>(endpoint + '/search?' + query).then(p => { if (active) setPage(p); })
      .catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [endpoint, filter, version, open]);
  useEffect(() => {
    const changed = (event: Event) => {
      if ((event as CustomEvent<string>).detail === projectId) { setSelected({}); setVersion(v => v + 1); }
    };
    window.addEventListener('factory-annotations-changed', changed);
    return () => window.removeEventListener('factory-annotations-changed', changed);
  }, [projectId]);
  const toggle = (id: string, revision: number) => setSelected(old => {
    const next = { ...old }; if (id in next) delete next[id]; else if (Object.keys(next).length < 100) next[id] = revision;
    return next;
  });
  const selectMatching = async () => {
    setBusy(true); setError('');
    try {
      const chosen: Record<string, number> = {};
      let offset: number | null = 0;
      while (offset !== null) {
        const query = new URLSearchParams(Object.entries({ ...filter, offset }).map(([k, v]) => [k, String(v)]));
        const result: Page = await request<Page>(endpoint + '/search?' + query);
        if (result.total > 100) throw new Error(tr('Narrow the filters to at most 100 threads.', 'Riduci i risultati a massimo 100 discussioni.'));
        for (const t of result.items) chosen[t.value.id] = t.revision;
        offset = result.nextOffset;
      }
      setSelected(chosen);
    } catch (e) { setError(e instanceof Error ? e.message : 'Request failed'); }
    finally { setBusy(false); }
  };
  const apply = async () => {
    setBusy(true); setError('');
    try {
      await request(endpoint + '/status-batch', 'POST', { changes: Object.entries(selected).map(([id, revision]) => ({ id, revision, status: target })) });
      setSelected({}); setVersion(v => v + 1);
      window.dispatchEvent(new CustomEvent('factory-annotations-changed', { detail: projectId }));
    } catch (e) { setError(e instanceof Error ? e.message : 'Request failed'); }
    finally { setBusy(false); }
  };
  return <section className="panel ui-card annotation-browser"><details onToggle={e => setOpen(e.currentTarget.open)}>
    <summary>{tr('Project review threads', 'Discussioni di revisione del progetto')}</summary>
    <div className="annotation-filters">
      <label>{tr('Artifact filter', 'Filtro artefatto')}<select className="ui-input" value={draft.path}
        onChange={e => setDraft({ ...draft, path: e.target.value })}><option value="">{tr('All artifacts', 'Tutti gli artefatti')}</option>
        {paths.map(p => <option key={p}>{p}</option>)}</select></label>
      <label>{tr('Status filter', 'Filtro stato')}<select className="ui-input" value={draft.status}
        onChange={e => setDraft({ ...draft, status: e.target.value })}>{Object.entries(labels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>
      <label>{tr('Tag filter', 'Filtro tag')}<Input maxLength={64} value={draft.tag} onChange={e => setDraft({ ...draft, tag: e.target.value })}/></label>
      <Button disabled={busy} onClick={() => { setSelected({}); setFilter({ ...draft, offset: 0 }); }}>{tr('Filter threads', 'Filtra discussioni')}</Button>
    </div>
    {page && <>
      <p>{tr('Matching threads', 'Discussioni corrispondenti')} · {page.total}</p>
      <div className="action-row">
        <Button variant="secondary" disabled={!page.items.length || busy} onClick={() => setSelected(old => {
          const next = { ...old }; for (const t of page.items) if (Object.keys(next).length < 100) next[t.value.id] = t.revision; return next;
        })}>{tr('Select page', 'Seleziona pagina')}</Button>
        <Button variant="secondary" disabled={!page.total || page.total > 100 || busy} onClick={() => void selectMatching()}>
          {tr('Select all matching', 'Seleziona tutti i risultati')}</Button>
        <Button variant="secondary" disabled={busy} onClick={() => setSelected({})}>{tr('Clear selection', 'Svuota selezione')}</Button>
        <span>{Object.keys(selected).length} / 100 {tr('selected', 'selezionate')}</span>
      </div>
      {page.items.map(({ value: t, revision }) => <div className="annotation-row" key={t.id}>
        <label className="check-label"><input type="checkbox" checked={t.id in selected} disabled={busy}
          onChange={() => toggle(t.id, revision)}/>{t.tag} · {labels[t.status ?? 'open'] ?? t.status}</label>
        {paths.includes(t.anchor.path) ? <Button variant="ghost" size="sm" onClick={() => onArtifact(t.anchor.path)}>{t.anchor.path}</Button> :
          <small>{t.anchor.path} · {tr('Missing artifact', 'Artefatto mancante')}</small>}
        <pre>{t.anchor.quote}</pre><p>{t.messages[0]?.body}</p>
        {t.outdated && <small>{tr('Artifact changed', 'Artefatto modificato')}</small>}
      </div>)}
      <div className="action-row">
        <label>{tr('New status', 'Nuovo stato')}<select className="ui-input" value={target} onChange={e => setTarget(e.target.value)}>
          {['open', 'later', 'handled', 'dismissed'].map(s => <option key={s} value={s}>{labels[s]}</option>)}</select></label>
        <Button disabled={busy || !Object.keys(selected).length} onClick={() => void apply()}>{tr('Update selected', 'Aggiorna selezionate')}</Button>
      </div>
      <div className="action-row">
        <Button variant="secondary" disabled={filter.offset === 0 || busy} onClick={() => setFilter({ ...filter, offset: Math.max(0, filter.offset - 20) })}>{tr('Previous', 'Precedente')}</Button>
        <Button variant="secondary" disabled={page.nextOffset === null || busy} onClick={() => setFilter({ ...filter, offset: page.nextOffset ?? 0 })}>{tr('Next', 'Successiva')}</Button>
      </div>
    </>}
    {error && <p role="alert" className="alert error">{error}</p>}
    <Button variant="secondary" onClick={() => { setSelected({}); setVersion(v => v + 1); }}>{tr('Reload threads', 'Ricarica discussioni')}</Button>
  </details></section>;
}
