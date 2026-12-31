import { useState } from 'react';
import { Button } from './ui/button';
import { Textarea } from './ui/input';

export type SourceAssessment = {
  sourceIndex: number; verdict: string; authority: string; relevance: string; currency: string;
  corroboration: string; reason: string; corroboratingSourceIndexes: number[]; assessedAt: string;
};
type AssessmentInput = Omit<SourceAssessment, 'sourceIndex' | 'assessedAt'>;

export function SourceAssessmentEditor({ index, count, saved, italian, busy, onSave }: {
  index: number; count: number; saved?: SourceAssessment; italian: boolean; busy: boolean;
  onSave: (value: AssessmentInput) => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [draft, setDraft] = useState<AssessmentInput>(saved ? {
    verdict: saved.verdict, authority: saved.authority, relevance: saved.relevance, currency: saved.currency,
    corroboration: saved.corroboration, reason: saved.reason, corroboratingSourceIndexes: saved.corroboratingSourceIndexes
  } : { verdict: 'undetermined', authority: 'unassessed', relevance: 'unassessed', currency: 'unassessed',
    corroboration: 'unassessed', reason: '', corroboratingSourceIndexes: [] });
  const dimensions = [
    ['authority', tr('Authority', 'Autorevolezza')], ['relevance', tr('Relevance', 'Pertinenza')],
    ['currency', tr('Currency', 'Attualità')], ['corroboration', tr('Corroboration', 'Riscontro')]
  ] as const;
  const ratings: [string, string][] = [['unassessed', tr('Unassessed', 'Non valutato')],
    ['strong', tr('Strong', 'Forte')], ['uncertain', tr('Uncertain', 'Incerto')], ['weak', tr('Weak', 'Debole')]];
  const verdicts: [string, string][] = [['undetermined', tr('Undetermined', 'Indeterminato')],
    ['reliable', tr('Reliable', 'Attendibile')], ['mixed', tr('Mixed', 'Mista')], ['unreliable', tr('Unreliable', 'Non attendibile')]];
  return <details className="job"><summary>{tr('Source reliability assessment', 'Valutazione attendibilità fonte')}
    {saved && ' · ' + (verdicts.find(v => v[0] === saved.verdict)?.[1] ?? saved.verdict)}</summary>
    {saved && <p>{tr('Last assessed', 'Ultima valutazione')} · {new Date(saved.assessedAt).toLocaleString()}</p>}
    <p>{tr('Record your own assessment. A text match or a different host alone does not establish reliability or independence.',
      'Registra la tua valutazione. Una corrispondenza testuale o un host diverso da soli non dimostrano attendibilità o indipendenza.')}</p>
    <label>{tr('Overall verdict', 'Giudizio complessivo')}<select className="ui-input" value={draft.verdict}
      onChange={e => setDraft({ ...draft, verdict: e.target.value })}>
      {verdicts.map(([v, label]) => <option key={v} value={v}>{label}</option>)}</select></label>
    {dimensions.map(([field, label]) => <label key={field}>{label}<select className="ui-input" value={draft[field]}
      onChange={e => setDraft({ ...draft, [field]: e.target.value })}>
      {ratings.map(([v, text]) => <option key={v} value={v}>{text}</option>)}</select></label>)}
    {count > 1 && <fieldset><legend>{tr('Comparison sources', 'Fonti di confronto')}</legend>
      {Array.from({ length: count }, (_, i) => i).filter(i => i !== index).map(i => <label className="check-label" key={i}>
        <input type="checkbox" checked={draft.corroboratingSourceIndexes.includes(i)} onChange={e => setDraft(old => ({
          ...old, corroboratingSourceIndexes: e.target.checked ? [...old.corroboratingSourceIndexes, i] : old.corroboratingSourceIndexes.filter(n => n !== i)
        }))}/>{tr('Source', 'Fonte')} {i + 1}</label>)}</fieldset>}
    <label>{tr('Assessment reason', 'Motivo della valutazione')}<Textarea maxLength={1200} value={draft.reason}
      onChange={e => setDraft({ ...draft, reason: e.target.value })}/></label>
    <Button type="button" disabled={busy || !draft.reason.trim() || (draft.corroboration === 'strong' && !draft.corroboratingSourceIndexes.length)}
      onClick={() => onSave(draft)}>{tr('Save assessment', 'Salva valutazione')}</Button>
  </details>;
}
