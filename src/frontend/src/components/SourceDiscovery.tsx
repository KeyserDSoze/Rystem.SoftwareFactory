import { useState } from 'react';
import { request } from '../lib/api';
import { Button } from './ui/button';
import { Input } from './ui/input';

export type Source = { url: string; evidence: string };

export function SourceDiscovery({ projectId, italian, initialQuery = '', onSelect }: {
  projectId: string; italian: boolean; initialQuery?: string; onSelect: (s: Source) => void;
}) {
  const [query, setQuery] = useState(initialQuery);
  const [results, setResults] = useState<Source[]>([]);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [searched, setSearched] = useState(false);
  const tr = (en: string, it: string) => italian ? it : en;
  async function search() {
    setBusy(true); setError(''); setResults([]); setSearched(false);
    try {
      setResults(await request<Source[]>('/projects/' + projectId + '/research/search', 'POST', { query }));
      setSearched(true);
    } catch (e) { setError(e instanceof Error ? e.message : String(e)); }
    finally { setBusy(false); }
  }
  return <div className="job">
    <strong>{tr('Discover public sources', 'Trova fonti pubbliche')}</strong>
    <p>{tr('Search sends the exact query below to the configured external provider. Remove private information first.',
      'La ricerca invia la query qui sotto al provider esterno configurato. Rimuovi prima le informazioni riservate.')}</p>
    <label>{tr('Public query', 'Query pubblica')}<Input value={query} maxLength={200} onChange={e => setQuery(e.target.value)}/></label>
    <Button type="button" disabled={busy || !query.trim()} onClick={() => void search()}>{tr('Send search', 'Invia ricerca')}</Button>
    {error && <p role="alert">{error}</p>}
    {searched && !results.length && <p>{tr('No usable sources returned.', 'Nessuna fonte utilizzabile.')}</p>}
    {results.map(s => <div key={s.url}><p>{s.url}</p><p>{s.evidence}</p>
      <Button type="button" variant="secondary" onClick={() => onSelect(s)}>{tr('Use source', 'Usa fonte')}</Button></div>)}
  </div>;
}
