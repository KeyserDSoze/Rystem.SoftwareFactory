import { useState } from 'react';
import { request } from '../lib/api';
import { Button } from './ui/button';

type Candidate = { kind: 'trace' | 'usage'; id: string; revision: number; at: string; status: string };
type Preview = { days: number; cutoff: string; candidates: Candidate[] };
type Receipt = { id: string; deleted: Pick<Candidate, 'kind' | 'id' | 'revision'>[] };
const confirmationText = 'DELETE AI HISTORY';
const key = (c: Candidate) => c.kind + ':' + c.id;

export function AiHistoryRetention({ connected, italian, onPurged }: {
  connected: boolean; italian: boolean; onPurged: () => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [days, setDays] = useState('90');
  const [preview, setPreview] = useState<Preview | null>(null);
  const [selected, setSelected] = useState<string[]>([]);
  const [confirmation, setConfirmation] = useState('');
  const [receipt, setReceipt] = useState<Receipt | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const validDays = /^\d+$/.test(days) && Number(days) >= 30 && Number(days) <= 3650;
  function reset() { setPreview(null); setSelected([]); setConfirmation(''); setReceipt(null); setError(''); }
  async function inspect() {
    if (!connected || !validDays || busy) return;
    reset(); setBusy(true);
    try { setPreview(await request<Preview>('/ai/retention/preview', 'POST', { days: Number(days) })); }
    catch (e) { setError(e instanceof Error ? e.message : String(e)); }
    finally { setBusy(false); }
  }
  async function purge() {
    if (!preview || !selected.length || confirmation !== confirmationText || busy) return;
    setBusy(true); setError('');
    try {
      const selections = preview.candidates.filter(c => selected.includes(key(c)))
        .map(({ kind, id, revision }) => ({ kind, id, revision }));
      const result = await request<Receipt>('/ai/retention/purge', 'POST', { days: preview.days, selections, confirmation });
      setReceipt(result); setPreview(null); setSelected([]); setConfirmation(''); onPurged();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
      setPreview(null); setSelected([]); setConfirmation('');
    } finally { setBusy(false); }
  }
  return <details className="job"><summary>{tr('AI history retention', 'Conservazione cronologia AI')}</summary>
    <p>{tr('Preview eligible records before deleting. Deletion is permanent and can remove links from checkpoints. Back up required history first.',
      'Visualizza i record eliminabili prima di procedere. L’eliminazione è permanente e può rimuovere collegamenti dai checkpoint. Salva prima la cronologia necessaria.')}</p>
    <label>{tr('Retain days', 'Giorni di conservazione')} <input className="ui-input" type="number" min={30} max={3650}
      value={days} disabled={busy} onChange={e => { setDays(e.target.value); reset(); }}/></label>
    <Button variant="secondary" disabled={!connected || !validDays || busy} onClick={() => void inspect()}>
      {tr('Preview eligible records', 'Anteprima record eliminabili')}</Button>
    {preview && <div>
      <p>{tr('Before', 'Prima del')} · {new Date(preview.cutoff).toLocaleString()} · {preview.candidates.length}
        {' '}{tr('records shown, up to 100', 'record mostrati, massimo 100')}</p>
      {preview.candidates.map(c => <label key={key(c)} className="action-row">
        <input type="checkbox" checked={selected.includes(key(c))} disabled={busy}
          onChange={e => { const checked = e.target.checked; setSelected(old => checked ? [...old, key(c)] : old.filter(k => k !== key(c))); }}/>
        {c.kind} · {c.id} · {new Date(c.at).toLocaleString()} · {c.status}</label>)}
      {preview.candidates.length > 0 && <>
        <label>{tr('Type DELETE AI HISTORY to confirm', 'Scrivi DELETE AI HISTORY per confermare')}
          <input className="ui-input" value={confirmation} disabled={busy} onChange={e => setConfirmation(e.target.value)}/></label>
        <Button disabled={!connected || busy || selected.length === 0 || confirmation !== confirmationText}
          onClick={() => void purge()}>{tr('Delete selected records', 'Elimina record selezionati')}</Button>
      </>}
    </div>}
    {receipt && <p role="status">{tr('Deletion receipt', 'Ricevuta eliminazione')} · {receipt.id} · {receipt.deleted.length}</p>}
    {error && <p role="alert">{error}</p>}
  </details>;
}
