import { useCallback, useEffect, useState } from 'react';
import { request, type Stored } from '../lib/api';
import { Button } from './ui/button';
import { SourceDiscovery } from './SourceDiscovery';
import { Card } from './ui/card';
import { Input, Textarea } from './ui/input';
import { SourceAssessmentEditor, type SourceAssessment } from './SourceAssessmentEditor';

type Note = { id: string; topic: string; finding: string; sources: { url: string; evidence: string; provider?: string | null }[];
  status: string; decision: string | null;
  sourceChecks?: { sourceIndex: number; result: 'matched' | 'not-found'; checkedAt: string; pageTextSha256: string }[] | null;
  sourceAssessments?: SourceAssessment[] | null };

export function ResearchPanel({ projectId, italian }: { projectId: string; italian: boolean }) {
  const [notes, setNotes] = useState<Stored<Note>[]>([]);
  const [topic, setTopic] = useState('');
  const [finding, setFinding] = useState('');
  const [url, setUrl] = useState('');
  const [evidence, setEvidence] = useState('');
  const [provider, setProvider] = useState<string | null>(null);
  const [reason, setReason] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const refresh = useCallback(async () => setNotes(await request<Stored<Note>[]>('/projects/' + projectId + '/research')), [projectId]);
  useEffect(() => { void refresh().catch(e => setError(String(e))); }, [refresh]);
  async function perform(action: () => Promise<void>) {
    setBusy(true); setError('');
    try { await action(); await refresh(); } catch (e) { setError(e instanceof Error ? e.message : String(e)); }
    finally { setBusy(false); }
  }
  return <Card className="panel"><details><summary>{italian ? 'Ricerca e fonti' : 'Research and sources'} · {notes.length}</summary>
    {error && <p role="alert">{error}</p>}
    <SourceDiscovery projectId={projectId} italian={italian} onSelect={s => { setUrl(s.url); setEvidence(s.evidence); setProvider(s.provider ?? null); }}/>
    <form onSubmit={e => { e.preventDefault(); void perform(async () => {
      await request('/projects/' + projectId + '/research', 'POST', { topic, finding, sources: [{ url, evidence, ...(provider ? { provider } : {}) }],
        synthesize: !finding.trim() });
      setTopic(''); setFinding(''); setUrl(''); setEvidence(''); setProvider(null);
    }); }}>
      <label>{italian ? 'Tema' : 'Topic'}<Input required maxLength={200} value={topic} onChange={e => setTopic(e.target.value)}/></label>
      <label>HTTPS URL<Input required type="url" value={url} onChange={e => { setUrl(e.target.value); setProvider(null); }}/></label>
      <label>{italian ? 'Evidenza dalla fonte' : 'Source evidence'}<Textarea required maxLength={4000} value={evidence} onChange={e => { setEvidence(e.target.value); setProvider(null); }}/></label>
      {provider && <small>{italian ? 'Provider della ricerca' : 'Search provider'} · {provider}</small>}
      <label>{italian ? 'Conclusione, vuota per sintesi AI' : 'Finding, leave empty for AI synthesis'}<Textarea maxLength={12000} value={finding} onChange={e => setFinding(e.target.value)}/></label>
      <Button disabled={busy}>{italian ? 'Proponi ricerca' : 'Propose research'}</Button>
    </form>
    {notes.map(n => <div className="job" key={n.value.id}><strong>{n.value.topic}</strong> · {n.value.status}
      <p>{n.value.finding}</p>{n.value.sources.map((s, index) => {
        const check = n.value.sourceChecks?.find(c => c.sourceIndex === index);
        return <div key={index}><p><a href={s.url} target="_blank" rel="noreferrer">{s.url}</a> · {s.evidence}</p>
          {s.provider && <small>{italian ? 'Provider della ricerca' : 'Search provider'} · {s.provider}</small>}
          <p>{check ? (check.result === 'matched'
            ? italian ? 'Testo trovato nella pagina' : 'Text found in page'
            : italian ? 'Testo non trovato nell’estratto' : 'Text not found in retrieved excerpt')
            : italian ? 'Fonte non verificata' : 'Source not checked'}
            {check && ' · ' + new Date(check.checkedAt).toLocaleString()}</p>
          {n.value.status === 'pending' && <Button type="button" variant="secondary" disabled={busy}
            onClick={() => void perform(async () => {
              await request('/research/' + n.value.id + '/verify-source', 'POST', { revision: n.revision, sourceIndex: index });
            })}>{italian ? 'Verifica testo fonte' : 'Check source text'}</Button>}
          {(n.value.status === 'pending' || n.value.status === 'approved') &&
            <SourceAssessmentEditor key={n.value.id + ':' + n.revision + ':' + index} index={index} count={n.value.sources.length}
              saved={n.value.sourceAssessments?.find(a => a.sourceIndex === index)} italian={italian} busy={busy}
              onSave={assessment => void perform(async () => {
                await request('/research/' + n.value.id + '/assess-source', 'POST', { revision: n.revision, sourceIndex: index, assessment });
              })}/>}
        </div>;
      })}
      {n.value.status === 'pending' && <p>{italian ? 'Il confronto verifica la presenza del testo nell’estratto. Valuta comunque l’attendibilità della fonte.' :
        'The check compares text in the retrieved excerpt. Assess the source’s reliability separately.'}</p>}
      {n.value.decision && <p>{n.value.decision}</p>}
      {n.value.status === 'pending' && <><label>{italian ? 'Motivo della decisione' : 'Decision reason'}<Input value={reason} onChange={e => setReason(e.target.value)}/></label>
        {[true, false].map(approve => <Button key={String(approve)} variant="secondary" disabled={busy || !reason.trim()} onClick={() => void perform(async () => {
          await request('/research/' + n.value.id + '/decide', 'POST', { revision: n.revision, approve, reason }); setReason('');
        })}>{approve ? italian ? 'Approva' : 'Approve' : italian ? 'Rifiuta' : 'Reject'}</Button>)}</>}
    </div>)}
  </details></Card>;
}
