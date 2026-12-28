import { type AcceptanceProfile, type ProjectTeamPatch, type Settings, type WorkBudget } from '../lib/api';
import { Button } from './ui/button';
import { Input } from './ui/input';

export function PresetExtras({ value, overrides, roles, italian, onChange }: {
  value: ProjectTeamPatch; overrides: ProjectTeamPatch; roles: Settings['roles']; italian: boolean;
  onChange: (p: ProjectTeamPatch) => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const acceptance = overrides.acceptance ?? value.acceptance;
  const budget = overrides.budget ?? value.budget;
  function setAcceptance(a: AcceptanceProfile) { onChange({ ...overrides, acceptance: a, clearAcceptance: false }); }
  function setBudget(b: WorkBudget) { onChange({ ...overrides, budget: b, clearBudget: false }); }
  const defaultAcceptance: AcceptanceProfile = { reviewerRoleIds: [], projectManagerRoleId: roles.find(r => r.id === 'project-manager')?.id ?? roles[0]?.id ?? '',
    maxRounds: 2, minimumScore: 7 };
  return <>
    <div className="job"><label className="check-label"><input type="checkbox" checked={overrides.acceptance != null || !!overrides.clearAcceptance}
      onChange={e => {
        const next = { ...overrides };
        if (e.target.checked) { next.acceptance = acceptance ? structuredClone(acceptance) : defaultAcceptance; next.clearAcceptance = false; }
        else { delete next.acceptance; delete next.clearAcceptance; }
        onChange(next);
      }}/>{tr('Override acceptance team', 'Personalizza squadra di accettazione')}</label>
      {(overrides.acceptance != null || overrides.clearAcceptance) ? <>
        <label className="check-label"><input type="checkbox" checked={!!overrides.clearAcceptance}
          onChange={e => onChange(e.target.checked ? { ...overrides, acceptance: null, clearAcceptance: true } :
            { ...overrides, acceptance: defaultAcceptance, clearAcceptance: false })}/>{tr('Disable acceptance team', 'Disattiva squadra di accettazione')}</label>
        {!overrides.clearAcceptance && overrides.acceptance && <>
          <label>{tr('Acceptance reviewer IDs', 'ID revisori accettazione')}<Input key="acceptance-reviewers"
            defaultValue={overrides.acceptance.reviewerRoleIds.join(', ')} onChange={e => setAcceptance({ ...overrides.acceptance!,
              reviewerRoleIds: e.target.value.split(',').map(x => x.trim()).filter(Boolean) })}/></label>
          <label>{tr('Acceptance project manager', 'Capo progetto per accettazione')}<select className="ui-input"
            value={overrides.acceptance.projectManagerRoleId} onChange={e => setAcceptance({ ...overrides.acceptance!, projectManagerRoleId: e.target.value })}>
            {roles.map(r => <option key={r.id}>{r.id}</option>)}</select></label>
          {(['maxRounds', 'minimumScore', 'minimumReviewerAverage', 'minimumReviewerVotes'] as const).map(field => <label key={field}>
            {{ maxRounds: tr('Acceptance rounds', 'Cicli accettazione'), minimumScore: tr('Acceptance score', 'Punteggio accettazione'),
              minimumReviewerAverage: tr('Reviewer average', 'Media revisori'), minimumReviewerVotes: tr('Minimum votes', 'Voti minimi') }[field]}
            <Input type="number" min={field === 'maxRounds' ? 1 : 0} max={field === 'maxRounds' ? 5 : field === 'minimumReviewerVotes' ? 6 : 10}
              step={field === 'minimumScore' || field === 'minimumReviewerAverage' ? 0.1 : 1}
              value={overrides.acceptance![field] ?? ''} onChange={e => setAcceptance({ ...overrides.acceptance!,
                [field]: e.target.value === '' && field === 'minimumReviewerAverage' ? null : +e.target.value })}/></label>)}
          <details><summary>{tr('Acceptance criteria scores', 'Punteggi per criterio di accettazione')}</summary>
            {Object.entries(overrides.acceptance.criteriaTargets ?? {}).map(([k, v]) => <label key={k}>{k}
              <Input type="number" min={0} max={10} step={0.1} value={v} onChange={e => setAcceptance({ ...overrides.acceptance!,
                criteriaTargets: { ...overrides.acceptance!.criteriaTargets, [k]: +e.target.value } })}/>
              <Button variant="ghost" size="sm" onClick={() => setAcceptance({ ...overrides.acceptance!, criteriaTargets:
                Object.fromEntries(Object.entries(overrides.acceptance!.criteriaTargets ?? {}).filter(([key]) => key !== k)) })}>{tr('Remove', 'Rimuovi')}</Button>
            </label>)}
            <Button variant="secondary" size="sm" onClick={() => {
              const key = window.prompt(tr('Criterion name', 'Nome criterio'))?.trim();
              if (key) setAcceptance({ ...overrides.acceptance!, criteriaTargets: { ...overrides.acceptance!.criteriaTargets, [key]: 7 } });
            }}>{tr('Add criterion', 'Aggiungi criterio')}</Button>
          </details>
        </>}
      </> : <small>{tr('Inherited acceptance team', 'Squadra di accettazione ereditata')} · {JSON.stringify(value.acceptance ?? '—')}</small>}
    </div>
    <div className="job"><label className="check-label"><input type="checkbox" checked={overrides.budget != null || !!overrides.clearBudget}
      onChange={e => {
        const next = { ...overrides };
        if (e.target.checked) { next.budget = budget ? { ...budget } : {}; next.clearBudget = false; }
        else { delete next.budget; delete next.clearBudget; }
        onChange(next);
      }}/>{tr('Override preset budget', 'Personalizza budget del preset')}</label>
      {(overrides.budget != null || overrides.clearBudget) ? <>
        <label className="check-label"><input type="checkbox" checked={!!overrides.clearBudget}
          onChange={e => onChange({ ...overrides, budget: e.target.checked ? null : {}, clearBudget: e.target.checked })}/>
          {tr('Remove inherited budget', 'Rimuovi budget ereditato')}</label>
        {!overrides.clearBudget && (['maxCalls', 'maxCostUsd', 'maxMinutes'] as const).map(field => <label key={field}>
          {{ maxCalls: tr('Maximum calls', 'Chiamate massime'), maxCostUsd: tr('Maximum cost USD', 'Costo massimo USD'),
            maxMinutes: tr('Maximum minutes', 'Minuti massimi') }[field]}
          <Input type="number" min={field === 'maxCostUsd' ? 0.000001 : 1} step={field === 'maxCostUsd' ? 'any' : 1}
            value={overrides.budget?.[field] ?? ''} onChange={e => setBudget({ ...overrides.budget,
              [field]: e.target.value === '' ? null : +e.target.value })}/></label>)}
      </> : <small>{tr('Inherited budget', 'Budget ereditato')} · {JSON.stringify(value.budget ?? '—')}</small>}
    </div>
  </>;
}
