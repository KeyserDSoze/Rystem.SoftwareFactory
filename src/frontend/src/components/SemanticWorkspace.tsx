import { useEffect, useState } from 'react';
import { Button } from './ui/button';
import { Card } from './ui/card';
import { Input } from './ui/input';
import { request, type Project } from '../lib/api';

type Status = { exists: boolean; fresh: boolean; chunks: number; truncated: boolean; projectRevision: number | null };
type Results = { hits: { projectId: string; path: string; offset: number; snippet: string; score: number }[]; missingOrStale: string[] };

export function SemanticWorkspace({ project, revision, configured, italian }: {
  project: Project; revision: number; configured: boolean; italian: boolean;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [status, setStatus] = useState<Status | null>(null);
  const [query, setQuery] = useState('');
  const [suite, setSuite] = useState(false);
  const [results, setResults] = useState<Results | null>(null);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  useEffect(() => {
    let active = true;
    setResults(null); setError(''); setStatus(null);
    if (configured) request<Status>('/projects/' + project.id + '/semantic')
      .then(s => { if (active && typeof s?.exists === 'boolean') setStatus(s); })
      .catch(e => { if (active) setError(String(e)); });
    return () => { active = false; };
  }, [project.id, revision, configured]);
  async function build() {
    if (!window.confirm(tr('Send eligible project files to the configured embedding provider? This may incur costs.',
      'Inviare i file idonei al provider di embedding configurato? Potrebbero esserci costi.'))) return;
    setBusy(true); setError(''); setResults(null);
    try { setStatus(await request<Status>('/projects/' + project.id + '/semantic/build', 'POST', { revision })); }
    catch (e) { setError(String(e)); } finally { setBusy(false); }
  }
  async function search() {
    setBusy(true); setError('');
    try { setResults(await request<Results>('/projects/' + project.id + '/semantic/search', 'POST', { query, includeSuite: suite })); }
    catch (e) { setError(String(e)); } finally { setBusy(false); }
  }
  return <Card className="panel">
    <h2>{tr('Semantic code search', 'Ricerca semantica del codice')}</h2>
    {!configured ? <p>{tr('Configure an embedding model in Settings to use semantic search.', 'Configura un modello di embedding nelle Impostazioni per usare la ricerca semantica.')}</p> : <>
      <p>{status?.exists ? (status.fresh ? tr('Index is current', 'Indice aggiornato') : tr('Index is stale', 'Indice da aggiornare')) :
        tr('No index yet', 'Indice non ancora creato')}{status?.exists && ' · ' + status.chunks + (status.truncated ? tr(' · truncated', ' · parziale') : '')}</p>
      <Button variant="secondary" disabled={busy} onClick={build}>{tr('Build index', 'Crea indice')}</Button>
      <label>{tr('Search query', 'Cerca')}<Input value={query} maxLength={1000} onChange={e => setQuery(e.target.value)}/></label>
      {project.suiteId && <label className="check-label"><input type="checkbox" checked={suite} onChange={e => setSuite(e.target.checked)}/>
        {tr('Include software in this suite', 'Includi software della suite')}</label>}
      <Button variant="secondary" disabled={busy || !query.trim()} onClick={search}>{tr('Search', 'Cerca')}</Button>
      {results?.missingOrStale.length ? <p>{tr('Some indexes are missing or stale.', 'Alcuni indici mancano o non sono aggiornati.')} {results.missingOrStale.join(', ')}</p> : null}
      {results?.hits?.map(h => <details key={h.projectId + h.path + h.offset}><summary>{h.path} · {h.score.toFixed(2)} · {h.projectId}</summary><pre>{h.snippet}</pre></details>)}
    </>}
    {error && <p role="alert">{error}</p>}
  </Card>;
}
