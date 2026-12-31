import { useEffect, useState } from 'react';
import { request } from '../lib/api';
import { Button } from './ui/button';
import { Input } from './ui/input';

export type Source = { url: string; evidence: string; provider?: string | null };

export function SourceDiscovery({ projectId, italian, initialQuery = '', onSelect }: {
  projectId: string; italian: boolean; initialQuery?: string; onSelect: (s: Source) => void;
}) {
  const [query, setQuery] = useState(initialQuery);
  const [providers, setProviders] = useState<string[] | null>(null);
  const [providerError, setProviderError] = useState('');
  const [results, setResults] = useState<Source[]>([]);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [searched, setSearched] = useState(false);
  const [pageUrl, setPageUrl] = useState('');
  const [preview, setPreview] = useState<Source | null>(null);
  const [reading, setReading] = useState(false);
  const [pageError, setPageError] = useState('');
  const tr = (en: string, it: string) => italian ? it : en;
  useEffect(() => {
    let active = true;
    setProviders(null); setProviderError(''); setResults([]); setSearched(false);
    void request<string[]>('/projects/' + projectId + '/research/search-providers')
      .then(p => { if (active) setProviders(Array.isArray(p) ? p : []); })
      .catch(e => { if (active) setProviderError(e instanceof Error ? e.message : String(e)); });
    return () => { active = false; };
  }, [projectId]);
  async function search() {
    setBusy(true); setError(''); setResults([]); setSearched(false);
    try {
      setResults(await request<Source[]>('/projects/' + projectId + '/research/search', 'POST', { query, providers }));
      setSearched(true);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
      void request<string[]>('/projects/' + projectId + '/research/search-providers')
        .then(p => setProviders(Array.isArray(p) ? p : [])).catch(() => setProviders([]));
    }
    finally { setBusy(false); }
  }
  async function readPage(url: string) {
    setPageUrl(url); setPreview(null); setPageError(''); setReading(true);
    try { setPreview(await request<Source>('/projects/' + projectId + '/research/read-page', 'POST', { url })); }
    catch (e) { setPageError(e instanceof Error ? e.message : String(e)); }
    finally { setReading(false); }
  }
  return <div className="job">
    <strong>{tr('Discover public sources', 'Trova fonti pubbliche')}</strong>
    <p>{tr('Search sends the exact query to the first available configured provider, with fallback on recoverable errors. Remove private information first.',
      'La ricerca invia la query al primo provider configurato disponibile, con passaggio al successivo per errori recuperabili. Rimuovi prima le informazioni riservate.')}</p>
    {providers && <p>{tr('Provider order', 'Ordine dei provider')} · {providers.length ? providers.join(' → ') : tr('Not configured', 'Non configurato')}</p>}
    {providerError && <p role="alert">{providerError}</p>}
    <label>{tr('Public query', 'Query pubblica')}<Input value={query} maxLength={200} onChange={e => setQuery(e.target.value)}/></label>
    <Button type="button" disabled={busy || !query.trim() || !providers?.length} onClick={() => void search()}>{tr('Send search', 'Invia ricerca')}</Button>
    {error && <p role="alert">{error}</p>}
    {searched && !results.length && <p>{tr('No usable sources returned.', 'Nessuna fonte utilizzabile.')}</p>}
    {results.map(s => <div key={s.url}><p>{s.url}{s.provider && ' · ' + s.provider}</p><p>{s.evidence}</p>
      <Button type="button" variant="secondary" onClick={() => onSelect(s)}>{tr('Use source', 'Usa fonte')}</Button>
      <Button type="button" variant="secondary" disabled={reading} onClick={() => void readPage(s.url)}>{tr('Read page', 'Leggi pagina')}</Button></div>)}
    <div className="job"><strong>{tr('Read a source page', 'Leggi una pagina fonte')}</strong>
      <p>{tr('The server requests this URL from its host. Only configured hosts are allowed. Review the URL before reading.',
        'Il server richiede questo URL al sito. Sono consentiti solo i domini configurati. Controlla l’URL prima della lettura.')}</p>
      <label>HTTPS URL<Input type="url" value={pageUrl} disabled={reading} onChange={e => { setPageUrl(e.target.value); setPreview(null); setPageError(''); }}/></label>
      <Button type="button" variant="secondary" disabled={reading || !pageUrl.startsWith('https://')} onClick={() => void readPage(pageUrl)}>
        {reading ? '…' : tr('Read URL', 'Leggi URL')}</Button>
      {pageError && <p role="alert">{pageError}</p>}
      {preview && <><p>{preview.url}</p><p>{preview.evidence}</p>
        <Button type="button" variant="secondary" onClick={() => onSelect(preview)}>{tr('Use page text', 'Usa testo pagina')}</Button></>}
    </div>
  </div>;
}
