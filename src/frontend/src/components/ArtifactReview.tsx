import { useCallback, useEffect, useRef, useState } from 'react';
import { request, type Stored } from '../lib/api';
import { Button } from './ui/button';
import { Input, Textarea } from './ui/input';

export type AnnotationAnchor = { path: string; start: number; quote: string; contentHash: string };
export type AnnotationThread = { id: string; projectId: string; anchor: AnnotationAnchor; resolved: boolean; status?: string; tag?: string; outdated: boolean;
  messages: { author: string; body: string; at: string }[] };

// Textareas normalize CRLF and CR to LF. Convert their UTF-16 offsets back to the artifact.
function originalOffset(content: string, offset: number) {
  let original = 0, visible = 0;
  while (original < content.length && visible < offset) {
    if (content[original] === '\r' && content[original + 1] === '\n') original++;
    original++; visible++;
  }
  return original;
}

export function ArtifactReview({ projectId, projectRevision, path, content, italian }: {
  projectId: string; projectRevision: number; path: string; content: string; italian: boolean;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const source = useRef<HTMLTextAreaElement>(null);
  const [threads, setThreads] = useState<Stored<AnnotationThread>[]>([]);
  const [selection, setSelection] = useState<{ start: number; quote: string } | null>(null);
  const [body, setBody] = useState('');
  const [tag, setTag] = useState('general');
  const [tagDrafts, setTagDrafts] = useState<Record<string, string>>({});
  const [replies, setReplies] = useState<Record<string, string>>({});
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const endpoint = '/projects/' + projectId + '/annotations';
  const load = useCallback(async () => {
    const result = await request<Stored<AnnotationThread>[]>(endpoint + '?path=' + encodeURIComponent(path));
    setThreads(result);
  }, [endpoint, path]);
  useEffect(() => {
    let active = true;
    setThreads([]); setSelection(null); setBody(''); setReplies({}); setTagDrafts({}); setError('');
    void request<Stored<AnnotationThread>[]>(endpoint + '?path=' + encodeURIComponent(path))
      .then(result => { if (active) setThreads(result); }).catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [endpoint, path, content]);
  useEffect(() => {
    const changed = (event: Event) => {
      if ((event as CustomEvent<string>).detail === projectId) void load().catch(e => setError(String(e.message ?? e)));
    };
    window.addEventListener('factory-annotations-changed', changed);
    return () => window.removeEventListener('factory-annotations-changed', changed);
  }, [projectId, load]);
  const perform = async (action: () => Promise<void>) => {
    setBusy(true); setError('');
    try {
      await action(); await load();
      window.dispatchEvent(new CustomEvent('factory-annotations-changed', { detail: projectId }));
    }
    catch (e) { setError(e instanceof Error ? e.message : 'Request failed'); }
    finally { setBusy(false); }
  };
  return <section className="artifact-review">
    <label>{tr('Artifact text', 'Testo dell’artefatto')}
      <textarea className="ui-input artifact-source" ref={source} readOnly value={content} spellCheck={false}/></label>
    <p>{tr('Select up to 2000 characters to attach a review comment.', 'Seleziona fino a 2000 caratteri per aggiungere un commento.')}</p>
    <Button variant="secondary" disabled={busy} onClick={() => {
      if (!source.current) return;
      const start = originalOffset(content, source.current.selectionStart);
      const end = originalOffset(content, source.current.selectionEnd);
      if (end <= start || end - start > 2000) {
        setError(tr('Select between 1 and 2000 characters.', 'Seleziona da 1 a 2000 caratteri.')); return;
      }
      setError(''); setSelection({ start, quote: content.slice(start, end) });
    }}>{tr('Annotate selection', 'Annota selezione')}</Button>
    {selection && <div className="team-card">
      <pre>{selection.quote}</pre>
      <label>{tr('Tag', 'Tag')}<Input maxLength={64} value={tag} onChange={e => setTag(e.target.value)}/></label>
      <label>{tr('Review comment', 'Commento di revisione')}<Textarea maxLength={4000} value={body} onChange={e => setBody(e.target.value)}/></label>
      <div className="action-row">
        <Button disabled={busy || !body.trim()} onClick={() => void perform(async () => {
          await request(endpoint, 'POST', { projectRevision, path, ...selection, body, tag });
          setSelection(null); setBody('');
        })}>{tr('Add comment', 'Aggiungi commento')}</Button>
        <Button variant="secondary" disabled={busy} onClick={() => setSelection(null)}>{tr('Cancel', 'Annulla')}</Button>
      </div>
    </div>}
    <h3>{tr('Review threads', 'Discussioni di revisione')}</h3>
    {threads.length === 0 && <p>{tr('No comments on this artifact.', 'Nessun commento su questo artefatto.')}</p>}
    {threads.map(({ value: thread, revision }) => <div className="team-card" key={thread.id}>
      <strong>{({ open: tr('Open', 'Aperta'), later: tr('Later', 'Più tardi'), handled: tr('Handled', 'Gestita'),
        dismissed: tr('Dismissed', 'Scartata') } as Record<string, string>)[thread.status ?? (thread.resolved ? 'handled' : 'open')]} · {thread.anchor.start}</strong>
      <label>{tr('Tag', 'Tag')}<Input maxLength={64} value={tagDrafts[thread.id] ?? thread.tag ?? 'general'}
        onChange={e => setTagDrafts(old => ({ ...old, [thread.id]: e.target.value }))}/></label>
      {tagDrafts[thread.id] !== undefined && <Button variant="secondary" size="sm" disabled={busy} onClick={() => void perform(async () => {
        await request(endpoint + '/' + thread.id + '/tag', 'POST', { revision, tag: tagDrafts[thread.id] });
        setTagDrafts(old => { const next = { ...old }; delete next[thread.id]; return next; });
      })}>{tr('Save tag', 'Salva tag')}</Button>}
      <label>{tr('Thread status', 'Stato discussione')}
        <select className="ui-input" disabled={busy} value={thread.status ?? (thread.resolved ? 'handled' : 'open')}
          onChange={e => { const status = e.target.value; void perform(async () => {
            await request(endpoint + '/' + thread.id + '/status', 'POST', { revision, status });
          }); }}>
          <option value="open">{tr('Open', 'Aperta')}</option>
          <option value="later">{tr('Later', 'Più tardi')}</option>
          <option value="handled">{tr('Handled', 'Gestita')}</option>
          <option value="dismissed">{tr('Dismissed', 'Scartata')}</option>
        </select>
      </label>
      {thread.outdated && <p>{tr('Artifact changed since this comment.', 'L’artefatto è cambiato dopo questo commento.')}</p>}
      <pre>{thread.anchor.quote}</pre>
      {thread.messages.map((m, i) => <p key={i}><strong>{m.author}</strong> · {new Date(m.at).toLocaleString()}<br/>{m.body}</p>)}
      <label>{tr('Reply', 'Risposta')}<Textarea maxLength={4000} value={replies[thread.id] ?? ''}
        onChange={e => setReplies(old => ({ ...old, [thread.id]: e.target.value }))}/></label>
      <div className="action-row">
        <Button disabled={busy || !replies[thread.id]?.trim()} onClick={() => void perform(async () => {
          await request(endpoint + '/' + thread.id + '/reply', 'POST', { revision, body: replies[thread.id] });
          setReplies(old => ({ ...old, [thread.id]: '' }));
        })}>{tr('Send reply', 'Invia risposta')}</Button>
        <Button variant="secondary" disabled={busy} onClick={() => void perform(async () => {
          await request(endpoint + '/' + thread.id + '/resolve', 'POST', { revision, resolved: !thread.resolved });
        })}>{thread.resolved ? tr('Reopen', 'Riapri') : tr('Resolve', 'Risolvi')}</Button>
      </div>
    </div>)}
    <Button variant="secondary" disabled={busy} onClick={() => void perform(async () => {})}>{tr('Reload comments', 'Ricarica commenti')}</Button>
    {error && <p role="alert" className="alert error">{error}</p>}
  </section>;
}
