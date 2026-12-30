import { useEffect, useRef, useState } from 'react';
import { request } from '../lib/api';
import { Button } from './ui/button';

type Usage = { id: string; task: string; integrationId: string; model: string; status: string; at: string;
  durationMs: number; estimatedInputTokens: number; inputTokens: number | null; outputTokens: number | null; estimatedCostUsd: number | null };

export function AiUsagePanel({ connected, italian, focusedId, onClearFocus }: {
  connected: boolean; italian: boolean; focusedId?: string | null; onClearFocus?: () => void
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [rows, setRows] = useState<Usage[]>([]);
  const [error, setError] = useState('');
  const [refresh, setRefresh] = useState(0);
  const [focused, setFocused] = useState<Usage | null>(null);
  const [focusError, setFocusError] = useState('');
  const panel = useRef<HTMLElement>(null);
  useEffect(() => {
    setFocused(null); setFocusError('');
    if (!connected || !focusedId) return;
    let active = true;
    panel.current?.scrollIntoView({ block: 'start' });
    void request<Usage>('/ai/usage/' + focusedId).then(r => { if (active) setFocused(r); })
      .catch(e => { if (active) setFocusError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [connected, focusedId]);
  useEffect(() => {
    if (!connected) { setRows([]); return; }
    let active = true;
    void request<Usage[]>('/ai/usage').then(r => { if (active) { setRows(r); setError(''); } })
      .catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [connected, refresh]);
  const priced = rows.filter(r => r.estimatedCostUsd !== null);
  const cost = priced.reduce((sum, r) => sum + (r.estimatedCostUsd ?? 0), 0);
  return <section className="ui-card panel" ref={panel}><h2>{tr('AI usage', 'Utilizzo AI')}</h2>
    {focusedId && <div>
      <h3>{tr('Selected attempt', 'Tentativo selezionato')}</h3>
      <p>{focusedId}</p>
      {focused && <><p>{focused.task} · {focused.integrationId} · {focused.model}</p>
        <p>{focused.status} · {focused.inputTokens ?? '?'} / {focused.outputTokens ?? '?'} tokens</p>
        <p>{focused.durationMs} ms{focused.estimatedCostUsd !== null && ' · USD ' + focused.estimatedCostUsd.toFixed(4)}</p></>}
      {focusError && <p role="alert">{focusError}</p>}
      <Button variant="secondary" onClick={onClearFocus}>{tr('Show all attempts', 'Mostra tutti i tentativi')}</Button>
    </div>}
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
