import { useState } from 'react';
import { type ProjectTeamPatch, type ProjectTeamPreset, type ProjectWorkKind, type Settings } from '../lib/api';
import { Button } from './ui/button';
import { Input } from './ui/input';
import { PresetExtras } from './PresetExtras';

export const teamKinds: ProjectWorkKind[] = ['design', 'scaffold', 'tests', 'code', 'review'];
const fields: (keyof ProjectTeamPatch)[] = ['CreatorRoleId', 'ReviewerRoleIds', 'ProjectManagerRoleId', 'MaxRounds',
  'MinimumScore', 'MinimumReviewerAverage', 'MinimumReviewerVotes', 'ConsultantRoleIds', 'MaxResearchRequests', 'CriteriaTargets']
  .map(k => k[0].toLowerCase() + k.slice(1)) as (keyof ProjectTeamPatch)[];

export function TeamPresets({ value, onChange, italian }: {
  value: Settings; onChange: (v: Settings) => void; italian: boolean;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const presets = value.projectTeamPresets ?? [];
  const [kind, setKind] = useState<ProjectWorkKind>('design');
  const [criterion, setCriterion] = useState('');
  const update = (id: string, patch: Partial<ProjectTeamPreset>) =>
    onChange({ ...value, projectTeamPresets: presets.map(p => p.id === id ? { ...p, ...patch } : p) });
  const add = (activity: ProjectWorkKind, baseId: string | null) => {
    const roles = value.roles;
    const overrides: ProjectTeamPatch = baseId ? {} : {
      creatorRoleId: roles.find(r => r.task === (activity === 'tests' ? 'test-design' : activity === 'code' ? 'implementation' : activity === 'review' ? 'review' : 'analysis'))?.id ?? roles[0]?.id,
      reviewerRoleIds: roles.length ? [roles.find(r => r.id === 'reviewer')?.id ?? roles[0].id] : [],
      projectManagerRoleId: roles.find(r => r.id === 'project-manager')?.id ?? roles[0]?.id,
      maxRounds: 2, minimumScore: 7
    };
    onChange({ ...value, projectTeamPresets: [...presets, { id: 'team-' + crypto.randomUUID().slice(0, 8),
      name: baseId ? tr('New variation', 'Nuova variante') : tr('New preset', 'Nuovo preset'), kind: activity, baseId, overrides }] });
  };
  function inherited(p: ProjectTeamPreset, visited = new Set<string>()): ProjectTeamPatch {
    if (visited.has(p.id)) return {};
    visited.add(p.id);
    const parent = presets.find(x => x.id === p.baseId && x.kind === p.kind);
    const values = Object.fromEntries(Object.entries(p.overrides).filter(([, v]) => v !== null && v !== undefined));
    const result = { ...(parent ? inherited(parent, visited) : {}), ...values } as ProjectTeamPatch;
    if (p.overrides.clearReviewerAverage) result.minimumReviewerAverage = null;
    if (p.overrides.clearAcceptance) result.acceptance = null;
    if (p.overrides.clearBudget) result.budget = null;
    return result;
  }
  function patchField(p: ProjectTeamPreset, field: keyof ProjectTeamPatch, data: unknown) {
    const overrides = { ...p.overrides, [field]: data };
    if (field === 'minimumReviewerAverage') overrides.clearReviewerAverage = false;
    update(p.id, { overrides });
  }
  const labels: Record<string, string> = {
    creatorRoleId: tr('Lead contributor', 'Responsabile del contributo'),
    reviewerRoleIds: tr('Reviewer IDs', 'ID revisori'), projectManagerRoleId: tr('Project manager', 'Capo progetto'),
    maxRounds: tr('Maximum rounds', 'Cicli massimi'), minimumScore: tr('Minimum score', 'Punteggio minimo'),
    minimumReviewerAverage: tr('Reviewer average', 'Media revisori'), minimumReviewerVotes: tr('Minimum votes', 'Voti minimi'),
    consultantRoleIds: tr('Consultant IDs', 'ID consulenti'), maxResearchRequests: tr('Research requests', 'Richieste di ricerca'),
    criteriaTargets: tr('Criterion thresholds', 'Soglie per criterio')
  };
  const initial = (field: keyof ProjectTeamPatch): unknown => {
    if (field === 'reviewerRoleIds' || field === 'consultantRoleIds') return [];
    if (field === 'criteriaTargets') return {};
    if (field === 'creatorRoleId' || field === 'projectManagerRoleId') return value.roles[0]?.id ?? '';
    return field === 'maxRounds' ? 2 : field === 'minimumScore' || field === 'minimumReviewerAverage' ? 7 : 0;
  };
  return <section className="ui-card panel">
    <h2>{tr('Reusable team presets', 'Preset delle squadre riutilizzabili')}</h2>
    <p>{tr('Create a preset for an activity. A variation inherits its parent’s values until you override them.',
      'Crea un preset per un’attività. Una variante eredita i valori del padre fino a quando li personalizzi.')}</p>
    <div className="action-row"><label>{tr('Activity', 'Attività')}<select className="ui-input" value={kind} onChange={e => setKind(e.target.value as ProjectWorkKind)}>
      {teamKinds.map(k => <option key={k}>{k}</option>)}</select></label>
      <Button variant="secondary" disabled={!value.roles.length || presets.length >= 100} onClick={() => add(kind, null)}>
        {tr('Add preset', 'Aggiungi preset')}</Button></div>
    {teamKinds.map(k => <label key={k}>{k} · {tr('Default preset', 'Preset predefinito')}
      <select className="ui-input" value={value.projectTeamDefaults?.[k] ?? ''} onChange={e => {
        const defaults = { ...value.projectTeamDefaults };
        if (e.target.value) defaults[k] = e.target.value; else delete defaults[k];
        onChange({ ...value, projectTeamDefaults: defaults });
      }}><option value="">{tr('Existing assignment or built-in', 'Assegnazione esistente o predefinita')}</option>
        {presets.filter(p => p.kind === k).map(p => <option key={p.id} value={p.id}>{p.name}</option>)}</select>
    </label>)}
    {presets.map(p => <details className="team-card" key={p.id}><summary>{p.name} · {p.kind}</summary>
      <label>{tr('Preset name', 'Nome del preset')}<Input value={p.name} maxLength={120} onChange={e => update(p.id, { name: e.target.value })}/></label>
      <small>{p.id}</small>
      <label>{tr('Parent preset', 'Preset padre')}<select className="ui-input" value={p.baseId ?? ''} onChange={e => update(p.id, { baseId: e.target.value || null })}>
        <option value="">{tr('No parent', 'Nessun padre')}</option>
        {presets.filter(x => x.kind === p.kind && x.id !== p.id).map(x => <option key={x.id} value={x.id}>{x.name}</option>)}
      </select></label>
      {fields.map(field => {
        const isAverage = field === 'minimumReviewerAverage';
        const explicit = p.overrides[field] != null || (isAverage && !!p.overrides.clearReviewerAverage);
        const current = inherited(p)[field];
        return <div key={field} className="job"><label className="check-label"><input type="checkbox" checked={explicit}
          onChange={e => {
            if (e.target.checked) patchField(p, field, current ?? initial(field));
            else {
              const overrides = { ...p.overrides }; delete overrides[field];
              if (isAverage) delete overrides.clearReviewerAverage;
              update(p.id, { overrides });
            }
          }}/>{labels[field]}</label>
          {!explicit && <small>{tr('Inherited or default', 'Ereditato o predefinito')} · {JSON.stringify(current ?? '—')}</small>}
          {explicit && (field === 'creatorRoleId' || field === 'projectManagerRoleId' ?
            <select className="ui-input" aria-label={labels[field]} value={String(current ?? '')} onChange={e => patchField(p, field, e.target.value)}>
              {value.roles.map(r => <option key={r.id}>{r.id}</option>)}</select> :
            field === 'reviewerRoleIds' || field === 'consultantRoleIds' ?
              <Input aria-label={labels[field]} defaultValue={(Array.isArray(current) ? current : []).join(', ')}
                onChange={e => patchField(p, field, e.target.value.split(',').map(x => x.trim()).filter(Boolean))}/> :
            field === 'criteriaTargets' ? <div>
              {Object.entries(p.overrides.criteriaTargets ?? {}).map(([key, score]) => <label key={key}>{key}
                <Input type="number" min={0} max={10} step={0.5} value={score} onChange={e => patchField(p, field, { ...p.overrides.criteriaTargets, [key]: +e.target.value })}/>
                <Button variant="ghost" size="sm" onClick={() => patchField(p, field, Object.fromEntries(Object.entries(p.overrides.criteriaTargets ?? {}).filter(([k]) => k !== key)))}>{tr('Remove', 'Rimuovi')}</Button>
              </label>)}
              <Input aria-label={tr('Criterion name', 'Nome criterio')} value={criterion} onChange={e => setCriterion(e.target.value)}/>
              <Button variant="secondary" size="sm" disabled={!criterion.trim()} onClick={() => {
                patchField(p, field, { ...p.overrides.criteriaTargets, [criterion.trim()]: 7 }); setCriterion('');
              }}>{tr('Add criterion', 'Aggiungi criterio')}</Button>
            </div> : <div>
              {isAverage && <label className="check-label"><input type="checkbox" checked={!!p.overrides.clearReviewerAverage}
                onChange={e => update(p.id, { overrides: { ...p.overrides, minimumReviewerAverage: e.target.checked ? undefined : 7, clearReviewerAverage: e.target.checked } })}/>
                {tr('Clear inherited average', 'Rimuovi media ereditata')}</label>}
              {!(isAverage && p.overrides.clearReviewerAverage) && <Input aria-label={labels[field]} type="number" min={field === 'maxRounds' ? 1 : 0}
                max={field === 'maxRounds' ? 5 : field === 'maxResearchRequests' ? 3 : field === 'minimumReviewerVotes' ? 6 : 10}
                step={field === 'minimumScore' || isAverage ? 0.1 : 1} value={Number(current ?? 0)}
                onChange={e => patchField(p, field, +e.target.value)}/>}
            </div>)}
        </div>;
      })}
      <PresetExtras value={inherited(p)} overrides={p.overrides} roles={value.roles} italian={italian}
        onChange={overrides => update(p.id, { overrides })}/>
      <div className="action-row"><Button variant="secondary" disabled={presets.length >= 100} onClick={() => add(p.kind, p.id)}>
        {tr('Add variation', 'Aggiungi variante')}</Button>
        <Button variant="ghost" disabled={presets.some(x => x.baseId === p.id) || Object.values(value.projectTeamDefaults ?? {}).includes(p.id)}
          onClick={() => onChange({ ...value, projectTeamPresets: presets.filter(x => x.id !== p.id) })}>{tr('Remove preset', 'Rimuovi preset')}</Button></div>
    </details>)}
    <p>{tr('Save settings to publish changes. Project selections can still reference a removed preset; update those selections before running.',
      'Salva le impostazioni per pubblicare le modifiche. Se un progetto usa un preset rimosso, aggiorna la selezione prima di avviare.')}</p>
  </section>;
}
