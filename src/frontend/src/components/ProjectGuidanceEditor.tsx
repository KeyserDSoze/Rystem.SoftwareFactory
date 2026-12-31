import { useCallback, useEffect, useState } from 'react';
import { request, type Stored } from '../lib/api';
import { Button } from './ui/button';
import { Textarea } from './ui/input';

type Guidance = { text: string };

export function ProjectGuidanceEditor({ projectId, italian }: { projectId: string; italian: boolean }) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [saved, setSaved] = useState<Stored<Guidance> | null>(null);
  const [draft, setDraft] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState('');
  const path = '/projects/' + projectId + '/guidance';
  const load = useCallback(async () => {
    const result = await request<Stored<Guidance>>(path);
    if (!result?.value || typeof result.value.text !== 'string') throw new Error('Invalid guidance response.');
    setSaved(result); setDraft(result.value.text); setError(''); setNotice('');
  }, [path]);
  useEffect(() => {
    let active = true;
    setSaved(null); setDraft(''); setError(''); setNotice('');
    void request<Stored<Guidance>>(path).then(result => {
      if (!active) return;
      if (!result?.value || typeof result.value.text !== 'string') throw new Error('Invalid guidance response.');
      setSaved(result); setDraft(result.value.text);
    }).catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [path]);
  useEffect(() => {
    const changed = (event: Event) => {
      if ((event as CustomEvent<string>).detail !== projectId) return;
      if (saved && draft !== saved.value.text) {
        setNotice(tr('Guidance changed in Copilot. Reload to review it after saving or discarding your draft.',
          'La guida è cambiata in Copilot. Ricaricala dopo aver salvato o scartato la bozza.'));
      } else void load().catch(e => setError(String(e.message ?? e)));
    };
    window.addEventListener('factory-guidance-changed', changed);
    return () => window.removeEventListener('factory-guidance-changed', changed);
  }, [projectId, saved, draft, load, italian]);
  const perform = async (action: () => Promise<void>) => {
    setBusy(true); setError(''); setNotice('');
    try { await action(); } catch (e) { setError(e instanceof Error ? e.message : 'Request failed'); }
    finally { setBusy(false); }
  };
  return <details className="job"><summary>{tr('Standing project guidance', 'Guida permanente del progetto')}</summary>
    <p>{tr('Saved preferences apply from the next work step. A running AI call keeps its original guidance. Do not include secrets.',
      'Le preferenze salvate valgono dal prossimo passo. Una chiamata AI in corso conserva la guida iniziale. Non inserire segreti.')}</p>
    <label>{tr('Project guidance', 'Guida del progetto')}<Textarea maxLength={8000} value={draft} onChange={e => setDraft(e.target.value)}/></label>
    <div className="action-row">
      <Button disabled={busy || !saved || draft.trim() === saved.value.text} onClick={() => void perform(async () => {
        if (!saved) return;
        const result = await request<Stored<Guidance>>(path, 'PUT', { text: draft, revision: saved.revision });
        setSaved(result); setDraft(result.value.text); setNotice(tr('Guidance saved.', 'Guida salvata.'));
      })}>{tr('Save guidance', 'Salva guida')}</Button>
      <Button variant="secondary" disabled={busy} onClick={() => {
        if (saved && draft !== saved.value.text && !window.confirm(tr('Discard the unsaved draft?', 'Scartare la bozza non salvata?'))) return;
        void perform(load);
      }}>{tr('Reload guidance', 'Ricarica guida')}</Button>
    </div>
    {notice && <p role="status">{notice}</p>}{error && <p role="alert" className="alert error">{error}</p>}
  </details>;
}
