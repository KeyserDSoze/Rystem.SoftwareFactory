import { useEffect, useState } from 'react';
import { request, type Settings } from '../lib/api';
import { Button } from './ui/button';

type Snapshot = { integrationId: string; model: string; at: string; metadata: string; contextTokens: number | null;
  outputTokens: number | null; tools: string };

export function CapabilityProbe({ integrations, revision, italian, connected }: {
  integrations: Settings['integrations']; revision: number; italian: boolean; connected: boolean;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [results, setResults] = useState<Snapshot[]>([]);
  const [busy, setBusy] = useState('');
  const [error, setError] = useState('');
  useEffect(() => {
    let active = true;
    if (!connected) return;
    void request<Snapshot[]>('/ai/capabilities').then(x => { if (active && Array.isArray(x)) setResults(x); }).catch(() => {});
    return () => { active = false; };
  }, [revision, connected]);
  async function probe(id: string, testTools: boolean) {
    if (testTools && !window.confirm(tr('Run a small provider request to test tools? This may incur costs.',
      'Eseguire una richiesta al provider per verificare gli strumenti? Potrebbero esserci costi.'))) return;
    setBusy(id); setError('');
    try {
      const result = await request<Snapshot>('/ai/capabilities/probe', 'POST', { integrationId: id, testTools });
      setResults(old => [...old.filter(x => x.integrationId !== id), result]);
    } catch (e) { setError(String(e)); } finally { setBusy(''); }
  }
  return <section><h3>{tr('Provider capabilities', 'Capacità dei provider')}</h3>
    <p>{tr('Probe saved integrations. Metadata availability varies by provider. Tool tests can incur costs.',
      'Verifica le integrazioni salvate. I metadati dipendono dal provider. I test degli strumenti possono avere costi.')}</p>
    {integrations.filter(i => i.id).map(i => {
      const r = results.find(x => x.integrationId === i.id && x.model === i.model);
      return <div key={i.id} className="job"><strong>{i.id}</strong> · {i.model}
        {r && <p>{r.metadata} · {tr('Tools', 'Strumenti')} {r.tools} · {tr('Context', 'Contesto')} {r.contextTokens ?? '—'} ·
          {' '}{tr('Output', 'Output')} {r.outputTokens ?? '—'} · {new Date(r.at).toLocaleString()}</p>}
        <div className="action-row"><Button variant="secondary" size="sm" disabled={!connected || !!busy} onClick={() => void probe(i.id, false)}>
          {tr('Read metadata', 'Leggi metadati')}</Button>
          <Button variant="secondary" size="sm" disabled={!connected || !!busy} onClick={() => void probe(i.id, true)}>
            {tr('Test tools', 'Verifica strumenti')}</Button></div></div>;
    })}
    {error && <p role="alert">{error}</p>}
  </section>;
}
