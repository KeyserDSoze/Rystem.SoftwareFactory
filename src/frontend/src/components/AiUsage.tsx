import { useEffect, useState } from 'react';
import { request } from '../lib/api';
import { Button } from './ui/button';

type Usage = { id: string; task: string; integrationId: string; model: string; status: string; at: string;
  durationMs: number; estimatedInputTokens: number; inputTokens: number | null; outputTokens: number | null; estimatedCostUsd: number | null };

export function AiUsagePanel({ connected, italian }: { connected: boolean; italian: boolean }) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [rows, setRows] = useState<Usage[]>([]);
  const [error, setError] = useState('');
  const [refresh, setRefresh] = useState(0);
  useEffect(() => {
    if (!connected) { setRows([]); return; }
    let active = true;
    void request<Usage[]>('/ai/usage').then(r => { if (active) { setRows(r); setError(''); } })
      .catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [connected, refresh]);
  const priced = rows.filter(r => r.estimatedCostUsd !== null);
  const cost = priced.reduce((sum, r) => sum + (r.estimatedCostUsd ?? 0), 0);
  return <section className="ui-card panel"><h2>{tr('AI usage', 'Utilizzo AI')}</h2>
    <p>{tr('Last 200 provider attempts. Costs are estimates using configured prices and reported tokens.', 'Ultimi 200 tentativi. I costi sono stime basate sui prezzi configurati e sui token comunicati.')}</p>
    <p>{rows.length} · {tr('priced', 'con costo')} {priced.length} · USD {cost.toFixed(4)}</p>
    <Button variant="secondary" disabled={!connected} onClick={() => setRefresh(x => x + 1)}>{tr('Refresh usage', 'Aggiorna utilizzo')}</Button>
    <details><summary>{tr('Attempts', 'Tentativi')}</summary>
      {rows.map(r => <p key={r.id}>{new Date(r.at).toLocaleString()} · {r.task} · {r.integrationId} / {r.model} · {r.status} ·
        {' '}{r.inputTokens ?? '?'} / {r.outputTokens ?? '?'} tokens · {r.durationMs} ms
        {r.estimatedCostUsd !== null && ' · USD ' + r.estimatedCostUsd.toFixed(4)}</p>)}
    </details>{error && <p role="alert">{error}</p>}
  </section>;
}
