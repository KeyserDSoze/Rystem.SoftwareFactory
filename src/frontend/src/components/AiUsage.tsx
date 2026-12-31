import { useEffect, useRef, useState } from 'react';
import { request } from '../lib/api';
import { Button } from './ui/button';
import { AiHistoryRetention } from './AiHistoryRetention';

type Usage = { id: string; task: string; integrationId: string; model: string; status: string; at: string;
  durationMs: number; estimatedInputTokens: number; inputTokens: number | null; outputTokens: number | null; estimatedCostUsd: number | null;
  requestId?: string | null; targetIndex?: number | null; attemptIndex?: number | null; mode?: string | null; estimateMethod?: string | null };
type Trace = { id: string; task: string; mode: string; startedAt: string; finishedAt: string | null; status: string;
  lastHeartbeatAt?: string | null; recoveredAt?: string | null;
  pendingAttempt?: { usageId: string; targetIndex: number; attemptIndex: number; integrationId: string; model: string; startedAt: string } | null;
  attempts: { usageId: string | null; targetIndex: number; attemptIndex: number; integrationId: string; model: string;
    provider: string; status: string; sent: boolean; retryScheduled: boolean; durationMs: number }[] };

function TraceDetails({ trace: t, italian }: { trace: Trace; italian: boolean }) {
  const tr = (en: string, it: string) => italian ? it : en;
  return <details className="job"><summary>{new Date(t.startedAt).toLocaleString()} · {t.task} · {t.mode} · {t.status}</summary>
    <p>{t.id}</p>
    {t.recoveredAt && <p>{t.pendingAttempt
      ? tr('Recovered after the request lease expired. Provider outcome is unknown.',
        'Recuperata dopo la scadenza della richiesta. L’esito del provider è sconosciuto.')
      : tr('Recovered after the request lease expired. Request completion is unknown.',
        'Recuperata dopo la scadenza della richiesta. Il completamento è sconosciuto.')} · {new Date(t.recoveredAt).toLocaleString()}</p>}
    {t.lastHeartbeatAt && <p>{tr('Last heartbeat', 'Ultimo segnale')} · {new Date(t.lastHeartbeatAt).toLocaleString()}</p>}
    {t.pendingAttempt && <p>{tr('Dispatch may have occurred', 'Invio eventualmente effettuato')} · {t.pendingAttempt.integrationId} / {t.pendingAttempt.model}
      {' · '}{tr('Target', 'Destinazione')} {t.pendingAttempt.targetIndex} · {tr('attempt', 'tentativo')} {t.pendingAttempt.attemptIndex}</p>}
    {t.attempts.map((a, i) => <p key={i}>
      {tr('Target', 'Destinazione')} {a.targetIndex} · {tr('attempt', 'tentativo')} {a.attemptIndex} · {a.integrationId} / {a.model} · {a.status}
      {' · '}{a.sent ? tr('Sent', 'Inviato') : tr('Not sent', 'Non inviato')} · {a.durationMs} ms
      {a.retryScheduled && ' · ' + tr('Retry scheduled', 'Nuovo tentativo previsto')}
    </p>)}
  </details>;
}

export function AiUsagePanel({ connected, italian, focusedId, onClearFocus }: {
  connected: boolean; italian: boolean; focusedId?: string | null; onClearFocus?: () => void
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [rows, setRows] = useState<Usage[]>([]);
  const [traces, setTraces] = useState<Trace[]>([]);
  const [traceError, setTraceError] = useState('');
  const [error, setError] = useState('');
  const [refresh, setRefresh] = useState(0);
  const [focused, setFocused] = useState<Usage | null>(null);
  const [focusError, setFocusError] = useState('');
  const [focusedTrace, setFocusedTrace] = useState<Trace | null>(null);
  const [focusedTraceError, setFocusedTraceError] = useState('');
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
    setFocusedTrace(null); setFocusedTraceError('');
    if (!connected || !focused?.requestId) return;
    let active = true;
    void request<Trace>('/ai/traces/' + focused.requestId).then(r => { if (active) setFocusedTrace(r); })
      .catch(e => { if (active) setFocusedTraceError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [connected, focused?.requestId]);
  useEffect(() => {
    if (!connected) { setRows([]); setTraces([]); return; }
    let active = true;
    void request<Trace[]>('/ai/traces').then(r => { if (active) { setTraces(r); setTraceError(''); } })
      .catch(e => { if (active) setTraceError(String(e.message ?? e)); });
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
        <p>{tr('Estimated input', 'Input stimato')} · {focused.estimatedInputTokens} · {focused.estimateMethod ?? 'characters'}</p>
        <p>{focused.durationMs} ms{focused.estimatedCostUsd !== null && ' · USD ' + focused.estimatedCostUsd.toFixed(4)}</p>
        {focused.requestId && <p>{tr('Request', 'Richiesta')} · {focused.requestId}</p>}</>}
      {focusedTrace && <TraceDetails trace={focusedTrace} italian={italian} />}
      {focusedTraceError && <p role="alert">{focusedTraceError}</p>}
      {focusError && <p role="alert">{focusError}</p>}
      <Button variant="secondary" onClick={onClearFocus}>{tr('Show all attempts', 'Mostra tutti i tentativi')}</Button>
    </div>}
    <p>{tr('Last 200 provider attempts. Costs are estimates using configured prices and reported tokens.', 'Ultimi 200 tentativi. I costi sono stime basate sui prezzi configurati e sui token comunicati.')}</p>
    <p>{rows.length} · {tr('priced', 'con costo')} {priced.length} · USD {cost.toFixed(4)}</p>
    <Button variant="secondary" disabled={!connected} onClick={() => setRefresh(x => x + 1)}>{tr('Refresh usage', 'Aggiorna utilizzo')}</Button>
    <details><summary>{tr('Attempts', 'Tentativi')}</summary>
      {rows.map(r => <p key={r.id}>{new Date(r.at).toLocaleString()} · {r.task} · {r.integrationId} / {r.model} · {r.status} ·
        {' '}{r.inputTokens ?? '?'} / {r.outputTokens ?? '?'} tokens · {r.durationMs} ms
        {' · '}{tr('Input estimate', 'Stima input')} {r.estimatedInputTokens} ({r.estimateMethod ?? 'characters'})
        {r.estimatedCostUsd !== null && ' · USD ' + r.estimatedCostUsd.toFixed(4)}</p>)}
    </details>
    <details><summary>{tr('Request traces', 'Tracce delle richieste')}</summary>
      <p>{tr('Each request groups its targets and retries. Indices start at zero.',
        'Ogni richiesta raggruppa destinazioni e tentativi. Gli indici partono da zero.')}</p>
      {traces.map(t => <TraceDetails key={t.id} trace={t} italian={italian} />)}
      {traceError && <p role="alert">{traceError}</p>}
    </details>
    <AiHistoryRetention connected={connected} italian={italian} onPurged={() => { setRefresh(x => x + 1); if (focusedId) onClearFocus?.(); }}/>
    {error && <p role="alert">{error}</p>}
  </section>;
}
