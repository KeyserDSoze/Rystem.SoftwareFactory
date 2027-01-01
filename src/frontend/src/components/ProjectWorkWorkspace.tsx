import { useCallback, useEffect, useRef, useState } from 'react';
import { request, type Decision, type ProjectWorkKind, type ProjectTeamProfile, type ProjectWorkRun, type Feature, type Project, type Settings, type Stored } from '../lib/api';
import { Button } from './ui/button';
import { SourceDiscovery, type Source } from './SourceDiscovery';
import { ProjectTeamSelector } from './ProjectTeamSelector';
import { ProjectStakeholderEditor } from './ProjectStakeholderEditor';
import { ProjectGuidanceEditor } from './ProjectGuidanceEditor';
import { VersionAssistant } from './VersionAssistant';
import { DesignRevisionForm } from './DesignRevisionForm';
import { ArtifactPicker, ArtifactWorkForm, artifactKindAt, isArtifactKind, matchesArtifact as matchesAvailable, type ArtifactKind, type ArtifactMode } from './ArtifactWorkForm';
import { Input, Textarea } from './ui/input';

const kinds: ProjectWorkKind[] = ['design', 'scaffold', 'tests', 'code', 'review'];
const flatten = (fs: Feature[]): Feature[] => fs.flatMap(f => [f, ...flatten(f.children)]);
const available = (stage: Project['stage']): ProjectWorkKind[] => {
  switch (stage) {
    case 'Draft': case 'DesignReady': return ['design'];
    case 'DesignApproved': return ['scaffold'];
    case 'ScriptApproved': case 'TestsReady': return ['tests'];
    case 'RedVerified': case 'CodeReady': return ['code'];
    case 'GreenVerified': return ['review'];
    default: return [];
  }
};

const evaluable = (project: Project): ProjectWorkKind[] => {
  const stage = project.stage;
  const after = (stages: Project['stage'][]) => stages.includes(stage);
  return kinds.filter(kind => {
    if (kind === 'design') return project.features.length > 0;
    if (kind === 'review') return !!project.review?.trim();
    if (kind === 'tests') return after(['TestsReady', 'RedVerified', 'CodeReady', 'GreenVerified', 'Reviewed']) &&
      project.artifacts.some(a => a.path.startsWith('tests/'));
    if (kind === 'code') return after(['CodeReady', 'GreenVerified', 'Reviewed']) &&
      project.artifacts.some(a => a.path.startsWith('src/'));
    return after(['ScriptReady', 'ScriptApproved', 'TestsReady', 'RedVerified', 'CodeReady', 'GreenVerified', 'Reviewed']) &&
      project.artifacts.some(a => !a.path.startsWith('tests/') && (!a.path.startsWith('src/') ||
        a.path.endsWith('.csproj') || a.path.endsWith('/package.json') || a.path.endsWith('.slnx')));
  });
};

export function ProjectTeamSettings({ value, onChange, italian }: {
  value: Settings; onChange: (v: Settings) => void; italian: boolean;
}) {
  const profiles = value.projectTeamProfiles ?? [];
  const tr = (en: string, it: string) => italian ? it : en;
  const update = (index: number, patch: Partial<ProjectTeamProfile>) =>
    onChange({ ...value, projectTeamProfiles: profiles.map((p, i) => i === index ? { ...p, ...patch } : p) });
  return <section className="ui-card panel"><h2>{tr('Project team assignments', 'Assegnazioni della squadra')}</h2>
    <p>{tr('Assign contributors, reviewers and the project manager to each activity. The project manager decides whether work proceeds.', 'Assegna collaboratori, revisori e capo progetto a ogni attività. Il capo progetto decide se proseguire.')}</p>
    {profiles.map((p, i) => <div className="team-card" key={i}>
      <label>{tr('Stage', 'Fase')}<select className="ui-input" value={p.kind} onChange={e => update(i, { kind: e.target.value as ProjectWorkKind })}>
        {kinds.filter(k => k === p.kind || !profiles.some(x => x.kind === k)).map(k => <option key={k}>{k}</option>)}</select></label>
      {(['creatorRoleId', 'projectManagerRoleId'] as const).map(field => <label key={field}>{field === 'creatorRoleId' ? tr('Lead contributor', 'Responsabile del contributo') : tr('Project manager', 'Capo progetto')}
        <select className="ui-input" value={p[field]} onChange={e => update(i, { [field]: e.target.value })}>
          {value.roles.map(r => <option key={r.id} value={r.id}>{r.id} · {r.task}</option>)}</select></label>)}
      <label>{tr('Reviewer IDs, comma separated', 'ID revisori separati da virgola')}
        <Input defaultValue={p.reviewerRoleIds.join(', ')} onChange={e => update(i, { reviewerRoleIds: e.target.value.split(',').map(x => x.trim()).filter(Boolean) })}/></label>
      <label>{tr('Consultant role IDs, comma separated', 'ID consulenti separati da virgola')}
        <Input defaultValue={(p.consultantRoleIds ?? []).join(', ')} onChange={e => update(i, {
          consultantRoleIds: e.target.value.split(',').map(x => x.trim()).filter(Boolean) })}/></label>
      <label>{tr('Maximum research requests', 'Richieste di ricerca massime')}<Input type="number" min={0} max={3}
        value={p.maxResearchRequests ?? 0} onChange={e => update(i, { maxResearchRequests: +e.target.value })}/></label>
      <label>{tr('Maximum rounds', 'Cicli massimi')}<Input type="number" min={1} max={5} value={p.maxRounds} onChange={e => update(i, { maxRounds: +e.target.value })}/></label>
      <label>{tr('Minimum score', 'Punteggio minimo')}<Input type="number" min={0} max={10} step={0.5} value={p.minimumScore} onChange={e => update(i, { minimumScore: +e.target.value })}/></label>
      <label>{tr('Reviewer average threshold', 'Soglia media revisori')}<Input type="number" min={0} max={10} step={0.5}
        value={p.minimumReviewerAverage ?? ''} onChange={e => update(i, { minimumReviewerAverage: e.target.value === '' ? null : +e.target.value,
          minimumReviewerVotes: e.target.value === '' ? 0 : p.minimumReviewerVotes })}/></label>
      <label>{tr('Minimum passing votes', 'Voti favorevoli minimi')}<Input type="number" min={0} max={p.reviewerRoleIds.length}
        value={p.minimumReviewerVotes ?? 0} onChange={e => update(i, { minimumReviewerVotes: +e.target.value })}/></label>
      <h3>{tr('Criterion targets', 'Soglie per criterio')}</h3>
      {Object.entries(p.criteriaTargets ?? {}).map(([criterion, target]) => <div key={criterion}>
        <label>{criterion}<Input type="number" min={0} max={10} step={0.5} value={target} onChange={e => update(i, {
          criteriaTargets: { ...p.criteriaTargets, [criterion]: +e.target.value } })}/></label>
        <Button variant="ghost" size="sm" onClick={() => update(i, { criteriaTargets: Object.fromEntries(
          Object.entries(p.criteriaTargets ?? {}).filter(([k]) => k !== criterion)) })}>{tr('Remove', 'Rimuovi')}</Button>
      </div>)}
      <Button variant="secondary" size="sm" disabled={Object.keys(p.criteriaTargets ?? {}).length >= 20} onClick={() => {
        let n = 1; while (Object.hasOwn(p.criteriaTargets ?? {}, 'criterion-' + n)) n++;
        const key = window.prompt(tr('Criterion name', 'Nome criterio'), 'criterion-' + n)?.trim();
        if (key && key.length <= 80 && !Object.hasOwn(p.criteriaTargets ?? {}, key))
          update(i, { criteriaTargets: { ...p.criteriaTargets, [key]: 7 } });
      }}>{tr('Add criterion', 'Aggiungi criterio')}</Button>
      <Button variant="ghost" size="sm" onClick={() => onChange({ ...value, projectTeamProfiles: profiles.filter((_, n) => n !== i) })}>{tr('Remove', 'Rimuovi')}</Button>
    </div>)}
    <Button variant="secondary" disabled={!value.roles.length || profiles.length >= kinds.length} onClick={() => {
      const kind = kinds.find(k => !profiles.some(p => p.kind === k));
      if (kind) onChange({ ...value, projectTeamProfiles: [...profiles, { kind, creatorRoleId: value.roles[0].id,
        reviewerRoleIds: [value.roles.at(-1)!.id], projectManagerRoleId: value.roles.find(r => r.id === 'project-manager')?.id ?? value.roles.at(-1)!.id, maxRounds: 2, minimumScore: 7 }] });
    }}>{tr('Add team assignment', 'Aggiungi assegnazione')}</Button>
  </section>;
}

function comparison(before: string, after: string) {
  const a = before.split('\n'), b = after.split('\n');
  let first = 0, last = 0;
  while (first < a.length && first < b.length && a[first] === b[first]) first++;
  while (last < a.length - first && last < b.length - first && a[a.length - last - 1] === b[b.length - last - 1]) last++;
  return [...a.slice(first, Math.min(a.length - last, first + 100)).map(x => '- ' + x),
    ...b.slice(first, Math.min(b.length - last, first + 100)).map(x => '+ ' + x)].join('\n') || 'No changes';
}

function ProjectChoices({ run, italian, disabled, onResolve }: {
  run: Stored<ProjectWorkRun>; italian: boolean; disabled: boolean;
  onResolve: (selections: { question: number; alternative: number | null; custom: string | null }[]) => void
}) {
  const choices = run.value.versions.at(-1)?.decision?.choices ?? [];
  const [values, setValues] = useState<{ alternative: number | null; custom: string }[]>(
    () => choices.map(c => ({ alternative: c.recommended, custom: '' })));
  const valid = values.length === choices.length && values.every(v => v.alternative !== null || v.custom.trim());
  return <div className="job"><h3>{italian ? 'Scelte da confermare' : 'Project choices'}</h3>
    <p>{italian ? 'Conferma le raccomandazioni o scegli un’alternativa. Una scelta diversa richiede una nuova proposta.' :
      'Confirm the recommendations or choose an alternative. A different choice requires a new candidate.'}</p>
    {choices.map((c, i) => <label key={i}>{c.question}<select className="ui-input"
      value={values[i]?.alternative ?? 'custom'} onChange={e => setValues(old => old.map((v, n) => n === i
        ? { ...v, alternative: e.target.value === 'custom' ? null : Number(e.target.value) } : v))}>
      {c.alternatives.map((a, n) => <option key={n} value={n}>{a}{n === c.recommended ? (italian ? ' · consigliata' : ' · recommended') : ''}</option>)}
      <option value="custom">{italian ? 'Risposta personalizzata' : 'Custom answer'}</option>
    </select>{values[i]?.alternative === null && <Textarea maxLength={1000} value={values[i].custom}
      onChange={e => setValues(old => old.map((v, n) => n === i ? { ...v, custom: e.target.value } : v))}/>}</label>)}
    <Button disabled={disabled || !valid || !choices.length} onClick={() => onResolve(values.map((v, question) => ({
      question, alternative: v.alternative, custom: v.alternative === null ? v.custom.trim() : null
    })))}>{italian ? 'Conferma scelte' : 'Confirm choices'}</Button>
  </div>;
}

export function ProjectWorkWorkspace({ project, revision, italian, running, requestedRun, onApplied }: {
  project: Project; revision: number; italian: boolean; running?: boolean; requestedRun?: string; onApplied: () => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [runs, setRuns] = useState<Stored<ProjectWorkRun>[]>([]);
  const [notes, setNotes] = useState<Decision[]>([]);
  const [selected, setSelected] = useState('');
  const [feature, setFeature] = useState('');
  const [choiceMode, setChoiceMode] = useState('off');
  const [evaluationKind, setEvaluationKind] = useState<ProjectWorkKind>('design');
  const [query, setQuery] = useState('');
  const [context, setContext] = useState<{ estimatedTokens: number; truncated: boolean; files: { path: string }[] } | null>(null);
  const [hits, setHits] = useState<{ path: string; snippet: string }[]>([]);
  const [plan, setPlan] = useState<{ kind: string; creator: string; reviewers: string[]; projectManager: string; maxRounds: number; minimumScore: number; maximumCalls: number; acceptanceReviewers?: string[] | null; acceptanceManager?: string | null; budget?: { maxCalls?: number | null; maxCostUsd?: number | null; maxMinutes?: number | null } | null }[]>([]);
  const [topic, setTopic] = useState('');
  const [reason, setReason] = useState('');
  const [decision, setDecision] = useState('open');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [activeRun, setActiveRun] = useState<string | null>(null);
  const stopRequested = useRef(false);
  const stepController = useRef<AbortController | null>(null);
  const [researchSource, setResearchSource] = useState<Source | null>(null);
  const [researchCheck, setResearchCheck] = useState<{ key: string; result: string } | null>(null);
  const [researchFinding, setResearchFinding] = useState('');
  const [researchReason, setResearchReason] = useState('');
  const [ideaSelection, setIdeaSelection] = useState<number[] | null>(null);
  const [findingSelection, setFindingSelection] = useState<number[]>([]);
  const [resolutionPaths, setResolutionPaths] = useState<string[]>([]);
  const [forkRound, setForkRound] = useState<number | null>(null);
  const [forkCandidate, setForkCandidate] = useState('');
  const base = '/projects/' + project.id;
  const reload = useCallback(async () => {
    const [r, n] = await Promise.all([request<Stored<ProjectWorkRun>[]>(base + '/work'), request<Decision[]>(base + '/decisions')]);
    setRuns(r); setNotes(n); return r;
  }, [base]);
  useEffect(() => { void reload().catch(e => setError(String(e.message ?? e))); }, [reload, revision]);
  useEffect(() => {
    const changed = (event: Event) => {
      if ((event as CustomEvent<string>).detail === project.id) void reload().catch(e => setError(String(e.message ?? e)));
    };
    window.addEventListener('factory-decisions-changed', changed);
    return () => window.removeEventListener('factory-decisions-changed', changed);
  }, [project.id, reload]);
  useEffect(() => { if (requestedRun) { setSelected(requestedRun); void reload().catch(() => undefined); } }, [requestedRun, reload]);
  const [teamVersion, setTeamVersion] = useState(0);
  const [planError, setPlanError] = useState('');
  const reloadPlan = useCallback(() => {
    setPlanError('');
    void request<typeof plan>(base + '/work/plan').then(setPlan).catch(e => {
      setPlan([]); setPlanError(String(e.message ?? e));
    });
  }, [base]);
  useEffect(reloadPlan, [reloadPlan, teamVersion]);
  useEffect(() => {
    if (!running) {
      void reload().then(r => {
        const pending = r.find(x => x.value.phase === 'awaiting-choice');
        if (pending) setSelected(pending.value.id);
      }).catch(() => undefined);
      return;
    }
    const timer = window.setInterval(() => { void reload().catch(() => undefined); }, 7000);
    return () => window.clearInterval(timer);
  }, [running, reload]);
  const run = runs.find(r => r.value.id === selected) ?? runs[0];
  const [reservations, setReservations] = useState<{ reservedUsd: number; actualUsd: number | null; at: string }[]>([]);
  useEffect(() => {
    let active = true;
    setReservations([]);
    if (run?.value.budget?.maxCostUsd != null) void request<typeof reservations>('/work/' + run.value.id + '/budget')
      .then(x => { if (active && Array.isArray(x)) setReservations(x); }).catch(() => undefined);
    return () => { active = false; };
  }, [run?.value.id, run?.value.calls, run?.value.budget?.maxCostUsd]);
  useEffect(() => { setIdeaSelection(null); setFindingSelection([]); setResolutionPaths([]); }, [run?.value.id]);
  useEffect(() => { setResearchSource(null); setResearchCheck(null); setResearchFinding(''); setResearchReason(''); }, [run?.value.id]);
  const perform = async (action: () => Promise<void>) => {
    setBusy(true); setError('');
    try { await action(); } catch (e) { setError(e instanceof Error ? e.message : 'Request failed'); }
    finally { setBusy(false); }
  };
  const evaluationKinds = evaluable(project);
  const selectedEvaluation = evaluationKinds.includes(evaluationKind) ? evaluationKind : evaluationKinds[0];
  const create = (kind: ProjectWorkKind, mode: 'create' | 'evaluate' | 'complete' | 'complete-fields' = 'create') => void perform(async () => {
    const r = await request<Stored<ProjectWorkRun>>(base + '/work', 'POST', { revision, kind,
      featureId: mode === 'evaluate' && kind !== 'design' ? null : feature || null,
      choiceMode: mode === 'evaluate' ? 'off' : choiceMode, mode });
    await reload(); setSelected(r.value.id);
  });
  const act = (action: 'step' | 'apply' | 'cancel') => {
    if (!run) return;
    void perform(async () => {
      if (action === 'step') {
        stopRequested.current = false; setActiveRun(run.value.id); stepController.current = new AbortController();
      }
      try {
        const r = await request<Stored<ProjectWorkRun>>('/work/' + run.value.id + '/' + action, 'POST', { revision: run.revision },
          action === 'step' ? stepController.current?.signal : undefined);
        await reload(); setSelected(r.value.id); if (action === 'apply') onApplied();
      } catch (e) {
        if (!(action === 'step' && stepController.current?.signal.aborted)) throw e;
        await reload();
      } finally { if (action === 'step') { stepController.current = null; setActiveRun(null); } }
    });
  };
  const advance = () => {
    if (!run) return;
    void perform(async () => {
      let r = run;
      stopRequested.current = false; setActiveRun(r.value.id); stepController.current = new AbortController();
      try {
        while (!stopRequested.current && ['brainstorm', 'consult', 'create', 'review', 'decide', 'acceptance-review', 'acceptance-decide'].includes(r.value.phase)) {
          r = await request<Stored<ProjectWorkRun>>('/work/' + r.value.id + '/step', 'POST', { revision: r.revision }, stepController.current.signal);
          setRuns(old => old.map(x => x.value.id === r.value.id ? r : x));
        }
        await reload();
      } catch (e) {
        if (!stepController.current?.signal.aborted) throw e;
        await reload();
      } finally { stepController.current = null; setActiveRun(null); }
    });
  };
  const interrupt = async () => {
    if (!run) return;
    if (!activeRun) { act('cancel'); return; }
    stopRequested.current = true;
    setError('');
    try {
      // The step may have completed since the last render. Read its current revision.
      const current = await request<Stored<ProjectWorkRun>>('/work/' + run.value.id);
      if (!['applied', 'cancelled'].includes(current.value.phase))
        await request('/work/' + run.value.id + '/cancel', 'POST', { revision: current.revision });
      stepController.current?.abort();
      await reload();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Cancellation failed');
      stopRequested.current = false;
    }
  };
  const fork = () => {
    if (!run || forkRound === null) return;
    void perform(async () => {
      JSON.parse(forkCandidate);
      const r = await request<Stored<ProjectWorkRun>>('/work/' + run.value.id + '/fork', 'POST',
        { revision: run.revision, round: forkRound, candidate: forkCandidate });
      await reload(); setSelected(r.value.id); setForkRound(null);
    });
  };
  const resolveResearch = (approve: boolean) => {
    if (!run) return;
    void perform(async () => {
      await request('/work/' + run.value.id + '/research/resolve', 'POST', {
        revision: run.revision, approve, finding: approve ? researchFinding : null,
        sources: approve && researchSource ? [researchSource] : [], reason: researchReason,
        verifySources: approve && researchCheck?.key === JSON.stringify(researchSource) && researchCheck.result === 'matched'
      });
      setResearchSource(null); setResearchCheck(null); setResearchFinding(''); setResearchReason(''); await reload();
    });
  };
  const modeLabel = (mode: ProjectWorkRun['mode']) => mode === 'evaluate' ? tr('evaluation', 'valutazione') :
    mode === 'complete' ? tr('completion', 'completamento') :
    mode === 'complete-fields' ? tr('field completion', 'completamento campi') :
    mode === 'resolve' ? tr('resolution', 'risoluzione') :
    mode === 'refine' ? tr('refinement', 'rifinitura') : mode === 'rewrite' ? tr('rewrite', 'riscrittura') : '';
  const currentArtifactKind = artifactKindAt(project.stage);
  const sourceArtifactKind = run && isArtifactKind(run.value.kind) ? run.value.kind : null;
  const sourceVersion = run?.value.mode === 'evaluate' && (run.value.kind === 'design' || sourceArtifactKind) &&
    run.value.phase === 'evaluated' ? run.value.versions[0] : undefined;
  const sourceFindings = sourceVersion ? [
    ...sourceVersion.reviews.flatMap(r => r.findings.map(finding => ({ roleId: r.roleId, stage: 'review', finding }))),
    ...(sourceVersion.acceptanceReviews ?? []).flatMap(r => r.findings.map(finding => ({ roleId: r.roleId, stage: 'acceptance', finding })))
  ] : [];
  const canResolve = !!sourceVersion && (sourceArtifactKind ? currentArtifactKind === sourceArtifactKind : project.stage === 'DesignReady') &&
    run?.value.baseRevision === revision;
  const startArtifactWork = (kind: ArtifactKind, mode: ArtifactMode, paths: string[], objective?: string) => void perform(async () => {
    const result = await request<Stored<ProjectWorkRun>>(base + '/work', 'POST', {
      revision, kind, featureId: null, choiceMode: 'off', mode, artifactPaths: paths, objective
    });
    await reload(); setSelected(result.value.id);
  });
  const resolveFindings = () => {
    if (!run || !canResolve || !findingSelection.length || (sourceArtifactKind && !resolutionPaths.length)) return;
    void perform(async () => {
      const result = await request<Stored<ProjectWorkRun>>(base + '/work', 'POST', {
        revision, kind: run.value.kind, featureId: run.value.featureId, choiceMode: 'off', mode: 'resolve',
        sourceRunId: run.value.id, sourceRunRevision: run.revision, findingIndexes: findingSelection,
        artifactPaths: sourceArtifactKind ? resolutionPaths : undefined
      });
      await reload(); setSelected(result.value.id);
    });
  };
  const pretty = (s: string) => { try { return JSON.stringify(JSON.parse(s), null, 2); } catch { return s; } };
  return <section className="ui-card panel work-panel">
    <h2>{tr('Project team workspace', 'Area squadra di progetto')}</h2>
    <p>{tr('Create, review and decide on a deliverable. Apply only after inspecting the candidate.', 'Crea, valuta e decidi sul risultato. Applica dopo aver esaminato la proposta.')}</p>
    <ProjectTeamSelector key={project.id} projectId={project.id} italian={italian} onSaved={() => setTeamVersion(v => v + 1)}/>
    <ProjectStakeholderEditor key={'stakeholders-' + project.id} projectId={project.id} italian={italian}/>
    <ProjectGuidanceEditor key={'guidance-' + project.id} projectId={project.id} italian={italian}/>
    {planError && <p role="alert">{planError}</p>}
    <details><summary>{tr('Team work plan', 'Piano della squadra')}</summary>
      <p>{tr('Call estimates exclude provider retries and the optional extra round for user choices.', 'Le stime escludono i tentativi del provider e il ciclo aggiuntivo per le scelte utente.')}</p>
      {plan.map(p => <p key={p.kind}><strong>{p.kind}</strong> · {p.creator} → {p.reviewers.join(', ')} → {p.projectManager} · {p.maxRounds} × · ≥ {p.minimumScore} · ≤ {p.maximumCalls} AI
        {p.acceptanceManager && <span> · {tr('Acceptance', 'Accettazione')}: {p.acceptanceReviewers?.join(', ')} → {p.acceptanceManager}</span>}
        {p.budget && <span> · {tr('Budget', 'Budget')}: {JSON.stringify(p.budget)}</span>}</p>)}
    </details>
    <div className="action-row"><label>{tr('Feature scope', 'Ambito funzionalità')}
      <select className="ui-input" value={feature} onChange={e => setFeature(e.target.value)}>
        <option value="">{tr('Whole project', 'Intero progetto')}</option>
        {flatten(project.features).map(f => <option key={f.id} value={f.id}>{f.name}</option>)}</select></label>
      <label>{tr('User choices', 'Scelte utente')}<select className="ui-input" value={choiceMode} onChange={e => setChoiceMode(e.target.value)}>
        <option value="off">{tr('Automatic', 'Automatiche')}</option>
        <option value="before-apply">{tr('Before applying', 'Prima di applicare')}</option>
        <option value="loop">{tr('Each review round', 'A ogni ciclo')}</option>
      </select></label>
      {available(project.stage).map(k => <Button variant="secondary" key={k} disabled={busy || (!!feature && (k === 'scaffold' || k === 'review' || project.stage === 'Draft'))}
        onClick={() => create(k)}>{tr('Start', 'Avvia')} {k}</Button>)}
      {project.stage === 'DesignReady' && project.features.length > 0 &&
        <Button variant="secondary" disabled={busy || !!running} onClick={() => create('design', 'complete')}>
          {tr('Complete design', 'Completa il disegno')}</Button>}
      {project.stage === 'DesignReady' && project.features.length > 0 &&
        <Button variant="secondary" disabled={busy || !!running} onClick={() => create('design', 'complete-fields')}>
          {tr('Complete design fields', 'Completa i campi del disegno')}</Button>}</div>
    {project.stage === 'DesignReady' && project.features.length > 0 &&
      <DesignRevisionForm italian={italian} disabled={busy || !!running} onStart={(mode, objective) => void perform(async () => {
        const r = await request<Stored<ProjectWorkRun>>(base + '/work', 'POST', {
          revision, kind: 'design', featureId: feature || null, choiceMode: 'off', mode, objective
        });
        await reload(); setSelected(r.value.id);
      })}/>}
    {currentArtifactKind && project.artifacts.some(a => matchesAvailable(currentArtifactKind, a.path)) &&
      <ArtifactWorkForm key={project.id + ':' + currentArtifactKind} project={project} kind={currentArtifactKind} italian={italian}
        disabled={busy || !!running} onStart={(mode, paths, objective) => startArtifactWork(currentArtifactKind, mode, paths, objective)}/>}
    <details><summary>{tr('Evaluate existing work', 'Valuta il lavoro esistente')}</summary>
      <p>{tr('Review a saved deliverable without creating or applying changes.',
        'Valuta un risultato salvato senza creare o applicare modifiche.')}</p>
      {evaluationKinds.length ? <div className="action-row"><label>{tr('Deliverable', 'Risultato')}
        <select className="ui-input" value={selectedEvaluation} onChange={e => setEvaluationKind(e.target.value as ProjectWorkKind)}>
          {evaluationKinds.map(k => <option key={k} value={k}>{k}</option>)}
        </select></label>
        <Button variant="secondary" disabled={busy || !!running} onClick={() => create(selectedEvaluation, 'evaluate')}>
          {tr('Start evaluation', 'Avvia valutazione')}</Button></div> :
        <p>{tr('No saved deliverables are available yet.', 'Non ci sono ancora risultati salvati.')}</p>}
    </details>
    {runs.length > 0 && <label>{tr('Team work sessions', 'Sessioni della squadra')}<select className="ui-input" value={run?.value.id ?? ''} onChange={e => setSelected(e.target.value)}>
      {runs.map(r => <option key={r.value.id} value={r.value.id}>{r.value.kind} · {modeLabel(r.value.mode) ? modeLabel(r.value.mode) + ' · ' : ''}{r.value.featureId ?? 'all'} · {r.value.phase} · {r.value.id.slice(0, 8)}</option>)}</select></label>}
    {run && <div className="team-card">
      <strong>{run.value.kind} · {modeLabel(run.value.mode) ? modeLabel(run.value.mode) + ' · ' : ''}{run.value.phase} · {tr('round', 'ciclo')} {run.value.round}</strong>
      {run.value.objective && <p>{tr('Revision objective', 'Obiettivo della revisione')} · {run.value.objective}</p>}
      <p>{tr('Lead', 'Responsabile')} · {run.value.lineup.creator.id} · {tr('Reviewers', 'Revisori')} · {run.value.lineup.reviewers.map(r => r.id).join(', ')} · {tr('Project manager', 'Capo progetto')} · {run.value.lineup.projectManager.id} · {run.value.calls} AI</p>
      {!!run.value.stakeholderHistory?.length && <details><summary>{tr('Stakeholder history', 'Cronologia stakeholder')}</summary>
        {run.value.stakeholderHistory.map(s => <div key={s.firstCall}>
          <strong>{tr('Revision', 'Revisione')} {s.stakeholders.revision} · {tr('from call', 'dalla chiamata')} {s.firstCall} · {s.phase} · {s.round}</strong>
          {s.stakeholders.personas.map(p => <p key={p.id}>{p.name} · {p.role} · {p.goals.join(', ')} · {p.constraints.join(', ')}</p>)}
        </div>)}</details>}
      {!!run.value.guidanceHistory?.length && <details><summary>{tr('Guidance history', 'Cronologia della guida')}</summary>
        {run.value.guidanceHistory.map(g => <div key={g.firstCall}>
          <strong>{tr('Revision', 'Revisione')} {g.guidance.revision} · {tr('from call', 'dalla chiamata')} {g.firstCall} · {g.phase} · {g.round}</strong>
          <p>{g.guidance.text || tr('No guidance', 'Nessuna guida')}</p>
        </div>)}</details>}
      {run.value.acceptance && <p>{tr('Acceptance team', 'Squadra di accettazione')} ·
        {' '}{run.value.acceptance.reviewers.map(r => r.id).join(', ') || '—'} · {run.value.acceptance.projectManager.id}</p>}
      {run.value.budget && <p>{tr('Preset budget', 'Budget del preset')} · {JSON.stringify(run.value.budget)} · {run.value.calls} AI</p>}
      {run.value.budget?.maxCostUsd != null && <details><summary>{tr('Cost reservations', 'Costi e prenotazioni')} ·
        {' $'}{reservations.reduce((sum, r) => sum + (r.actualUsd ?? r.reservedUsd), 0).toFixed(4)}</summary>
        {reservations.map((r, i) => <p key={i}>{new Date(r.at).toLocaleString()} ·
          {' '}{r.actualUsd === null ? tr('Reserved', 'Riservato') : tr('Reported', 'Comunicata')} · ${(r.actualUsd ?? r.reservedUsd).toFixed(4)}</p>)}</details>}
      {sourceVersion && <div className="job design-findings" data-testid="design-findings">
        <h3>{sourceArtifactKind ? tr('Resolve file findings', 'Risolvi rilievi dei file') : tr('Resolve design findings', 'Risolvi rilievi del disegno')}</h3>
        <p>{tr('Select findings to address in a new reviewed proposal. The evaluation remains unchanged.',
          'Seleziona i rilievi da affrontare in una nuova proposta revisionata. La valutazione resta invariata.')}</p>
        {!canResolve && <p>{sourceArtifactKind
          ? tr('Resolution requires the current revision at the matching stage.', 'La risoluzione richiede la revisione corrente nella fase corrispondente.')
          : tr('This evaluation no longer matches the current design revision.', 'Questa valutazione non corrisponde più alla revisione corrente del disegno.')}</p>}
        {sourceArtifactKind && canResolve && <ArtifactPicker key={run?.value.id} project={project} kind={sourceArtifactKind}
          paths={resolutionPaths} onChange={setResolutionPaths} italian={italian} allowed={run?.value.artifactPaths} disabled={busy || !!running}/>}
        {sourceFindings.map((f, index) => <label className="check-label" key={index}>
          <input type="checkbox" checked={findingSelection.includes(index)}
            disabled={!canResolve || busy || (!findingSelection.includes(index) && findingSelection.length >= 100)}
            onChange={e => setFindingSelection(old => e.target.checked ? [...old, index] : old.filter(i => i !== index))}/>
          <span>#{index} · {f.roleId} · {f.stage} · {f.finding.severity}<br/>
            {f.finding.evidence} · {f.finding.recommendation}</span>
        </label>)}
        {!sourceFindings.length && <p>{tr('No findings to resolve.', 'Nessun rilievo da risolvere.')}</p>}
        <Button disabled={!canResolve || busy || !!running || !findingSelection.length || (!!sourceArtifactKind && !resolutionPaths.length)} onClick={resolveFindings}>
          {tr('Create resolution proposal', 'Crea proposta di risoluzione')}</Button>
      </div>}
      {run.value.resolution && <details><summary>{tr('Selected source findings', 'Rilievi di origine selezionati')} · {run.value.resolution.sourceRunId}</summary>
        {run.value.resolution.findings.map(f => <p key={f.index}>#{f.index} · {f.roleId} · {f.finding.evidence} · {f.finding.recommendation}</p>)}
      </details>}
      <div className="action-row">
        {['brainstorm', 'consult', 'create', 'review', 'decide', 'acceptance-review', 'acceptance-decide'].includes(run.value.phase) && <>
          <Button disabled={busy} onClick={() => act('step')}>{tr('Next step', 'Prossimo passo')}</Button>
          <Button variant="secondary" disabled={busy} onClick={advance}>{tr('Run to decision', 'Esegui fino alla decisione')}</Button></>}
        {run.value.phase === 'awaiting-approval' && <Button disabled={busy} onClick={() => act('apply')}>{tr('Apply candidate', 'Applica proposta')}</Button>}
        {!['applied', 'cancelled', 'evaluated'].includes(run.value.phase) && <Button variant="ghost"
          disabled={(busy && activeRun !== run.value.id) || !!running} onClick={() => void interrupt()}>{tr('Cancel run', 'Annulla esecuzione')}</Button>}
      </div>
      {run.value.phase === 'awaiting-choice' && <ProjectChoices key={run.value.id + ':' + run.value.round}
        run={run} italian={italian} disabled={busy || !!running} onResolve={selections => void perform(async () => {
          await request('/work/' + run.value.id + '/choices/resolve', 'POST', { revision: run.revision, selections });
          await reload();
        })}/>}
      {run.value.choiceAnswers?.map((a, i) => <p key={'choice-' + i}>{a.question} · {a.answer}</p>)}
      {run.value.phase === 'awaiting-research' && run.value.research?.at(-1) && <div className="job">
        <h3>{tr('Project manager research request', 'Richiesta di ricerca del capo progetto')}</h3>
        <p>{run.value.research.at(-1)!.request.reason}</p>
        <SourceDiscovery key={run.value.id + ':' + run.value.research.length} projectId={project.id} italian={italian}
          initialQuery={run.value.research.at(-1)!.request.query} onSelect={setResearchSource}/>
        <label>{tr('Source URL', 'URL fonte')}<Input value={researchSource?.url ?? ''} onChange={e =>
          setResearchSource({ url: e.target.value, evidence: researchSource?.evidence ?? '' })}/></label>
        <label>{tr('Source evidence', 'Evidenza della fonte')}<Textarea value={researchSource?.evidence ?? ''} onChange={e =>
          setResearchSource({ url: researchSource?.url ?? '', evidence: e.target.value })}/></label>
        <Button type="button" variant="secondary" disabled={busy || !researchSource?.url.startsWith('https://') || !researchSource.evidence.trim()}
          onClick={() => void perform(async () => {
            if (!researchSource) return;
            setResearchCheck(null);
            const result = await request<{ result: string }>(base + '/research/check-source', 'POST', researchSource);
            setResearchCheck({ key: JSON.stringify(researchSource), result: result.result });
          })}>{tr('Check source text', 'Verifica testo fonte')}</Button>
        {researchCheck?.key === JSON.stringify(researchSource) && <p>{researchCheck.result === 'matched'
          ? tr('Text found. It will be checked again on approval.', 'Testo trovato. Sarà ricontrollato all’approvazione.')
          : tr('Text not found in the retrieved excerpt. Review the source before deciding.', 'Testo non trovato nell’estratto. Valuta la fonte prima di decidere.')}</p>}
        <label>{tr('Finding to approve', 'Conclusione da approvare')}<Textarea maxLength={12000} value={researchFinding}
          onChange={e => setResearchFinding(e.target.value)}/></label>
        <label>{tr('Decision reason', 'Motivo della decisione')}<Input maxLength={2000} value={researchReason}
          onChange={e => setResearchReason(e.target.value)}/></label>
        <Button disabled={busy || !researchSource?.url.startsWith('https://') || !researchSource.evidence.trim() ||
          !researchFinding.trim() || !researchReason.trim()} onClick={() => resolveResearch(true)}>
          {tr('Approve evidence and continue', 'Approva evidenza e continua')}</Button>
        <Button variant="secondary" disabled={busy || !researchReason.trim()} onClick={() => resolveResearch(false)}>
          {tr('Decline request', 'Rifiuta richiesta')}</Button>
      </div>}
      {run.value.consultations?.map((x, i) => <details key={'consult-' + i}>
        <summary>{x.roleId} · {tr('consultation', 'consultazione')}</summary><pre>{x.text}</pre></details>)}
      {run.value.research?.filter(x => x.outcome !== 'pending').map((x, i) => <p key={'research-' + i}>
        {x.request.query} · {x.outcome}</p>)}
      {run.value.kind === 'design' && run.value.phase === 'create' && !run.value.versions.length && run.value.ideas.length > 0 && <div className="job">
        <h3>{tr('Select brainstorming ideas', 'Seleziona le idee del brainstorming')}</h3>
        <p>{tr('All ideas are included by default. Choose which ideas the lead should use.', 'Tutte le idee sono incluse per impostazione iniziale. Scegli quelle da usare.')}</p>
        {run.value.ideas.map((idea, i) => {
          const selected = ideaSelection ?? run.value.selectedIdeaIndexes ?? run.value.ideas.map((_, n) => n);
          return <label className="check-label" key={i}><input type="checkbox" checked={selected.includes(i)}
            onChange={e => setIdeaSelection(e.target.checked ? [...selected, i] : selected.filter(n => n !== i))}/>
            {idea.roleId} · {idea.text.slice(0, 100)}</label>;
        })}
        <Button variant="secondary" disabled={busy || running || ideaSelection === null} onClick={() => void perform(async () => {
          await request('/work/' + run.value.id + '/ideas/select', 'POST', { revision: run.revision, indexes: ideaSelection });
          setIdeaSelection(null); await reload();
        })}>{tr('Save idea selection', 'Salva selezione')}</Button>
      </div>}
      {run.value.ideas.map((x, i) => <details key={i}><summary>{x.roleId} · {tr('ideas', 'idee')}</summary><pre>{x.text}</pre></details>)}
      {run.value.versions.map((v, i) => <details key={v.round}><summary>{tr('Version', 'Versione')} {v.round} · {v.decision?.verdict ?? '…'} {v.decision?.score ?? ''}</summary>
        <pre>{comparison(i > 0 ? pretty(run.value.versions[i - 1].candidate) : '', pretty(v.candidate))}</pre>
        <details><summary>{tr('Full candidate', 'Proposta completa')}</summary><pre>{pretty(v.candidate)}</pre></details>
        {run.value.mode !== 'evaluate' && <Button variant="secondary" size="sm" disabled={busy || run.value.phase === 'applied' || run.value.phase === 'cancelled'} onClick={() => {
          setForkRound(v.round); setForkCandidate(pretty(v.candidate));
        }}>{tr('Fork or edit candidate', 'Crea variante o modifica')}</Button>}
        {v.reviews.map((r, n) => <div key={n}><strong>{r.roleId}</strong><pre>{JSON.stringify({ findings: r.findings, score: r.score, criteria: r.criteria }, null, 2)}</pre></div>)}
        {v.decision && <pre>{JSON.stringify(v.decision, null, 2)}</pre>}
        {v.acceptanceReviews?.map((r, n) => <div key={'acceptance-' + n}><strong>{tr('Acceptance', 'Accettazione')} · {r.roleId}</strong>
          <pre>{JSON.stringify(r, null, 2)}</pre></div>)}
        {v.acceptanceDecision && <pre>{JSON.stringify(v.acceptanceDecision, null, 2)}</pre>}</details>)}
      {forkRound !== null && <div className="copilot-form">
        <label>{tr('Variant JSON', 'JSON variante')} · {forkRound}<Textarea value={forkCandidate} onChange={e => setForkCandidate(e.target.value)}/></label>
        <div className="action-row"><Button disabled={busy} onClick={fork}>{tr('Review variant', 'Valuta variante')}</Button>
          <Button variant="ghost" onClick={() => setForkRound(null)}>{tr('Cancel', 'Annulla')}</Button></div>
      </div>}
    </div>}
    <details><summary>{tr('Context and code search', 'Contesto e ricerca nel codice')}</summary>
      <div className="inline-form"><label>{tr('Search terms', 'Termini')}<Input value={query} onChange={e => setQuery(e.target.value)}/></label>
        <Button disabled={busy || !query.trim()} onClick={() => void perform(async () => {
          const q = encodeURIComponent(query);
          const [c, h] = await Promise.all([request<NonNullable<typeof context>>(base + '/context?query=' + q),
            request<typeof hits>(base + '/search?query=' + q)]);
          setContext(c); setHits(h);
        })}>{tr('Search', 'Cerca')}</Button></div>
      {context && <p>~{context.estimatedTokens} token · {context.truncated ? tr('truncated', 'ridotto') : tr('complete', 'completo')} · {context.files.length} files</p>}
      {hits.map(h => <details key={h.path}><summary>{h.path}</summary><pre>{h.snippet}</pre></details>)}
    </details>
    <details><summary>{tr('Decision memory', 'Memoria delle decisioni')} · {notes.length}</summary>
      {notes.map((n, i) => <p key={i}><strong>{n.topic} · {n.decision}</strong> — {n.reason}</p>)}
      <form className="copilot-form" onSubmit={e => { e.preventDefault(); void perform(async () => {
        await request(base + '/decisions', 'POST', { topic, decision, reason }); setTopic(''); setReason(''); await reload();
      }); }}>
        <label>{tr('Topic', 'Argomento')}<Input required maxLength={200} value={topic} onChange={e => setTopic(e.target.value)}/></label>
        <select className="ui-input" aria-label="Decision" value={decision} onChange={e => setDecision(e.target.value)}>
          {['open', 'accepted', 'rejected'].map(d => <option key={d}>{d}</option>)}</select>
        <label>{tr('Reason', 'Motivo')}<Textarea required maxLength={4000} value={reason} onChange={e => setReason(e.target.value)}/></label>
        <Button disabled={busy || !topic.trim() || !reason.trim()}>{tr('Remember decision', 'Memorizza decisione')}</Button>
      </form>
    </details>
    {error && <p role="alert" className="alert error">{error}</p>}
  </section>;
}

export function VersionHistory({ project, revision, busyWithAutopilot, italian, onRestored }: {
  project: Project; revision: number; busyWithAutopilot: boolean; italian: boolean; onRestored: () => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [versions, setVersions] = useState<{ revision: number; stage: string; savedAt: string }[]>([]);
  const [snapshot, setSnapshot] = useState<Project | null>(null);
  const [target, setTarget] = useState('');
  const [file, setFile] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const base = '/projects/' + project.id + '/versions';
  const selectionRequest = useRef(0);
  useEffect(() => {
    let active = true;
    selectionRequest.current++;
    setSnapshot(null); setTarget(''); setFile('');
    void request<typeof versions>(base).then(v => { if (active) setVersions(v); })
      .catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [base, revision]);
  const choose = async (value: string) => {
    const requestId = ++selectionRequest.current;
    setTarget(value); setSnapshot(null); setFile(''); setError('');
    if (!value) return;
    try { const result = await request<{ project: Project }>(base + '/' + value);
      if (requestId === selectionRequest.current) setSnapshot(result.project); }
    catch (e) { if (requestId === selectionRequest.current) setError(e instanceof Error ? e.message : 'Version unavailable.'); }
  };
  const restore = async () => {
    if (!target || !window.confirm(tr('Restore this project version? The current version will be saved.', 'Ripristinare questa versione? La versione corrente verrà conservata.'))) return;
    setBusy(true); setError('');
    try { await request(base + '/' + target + '/restore', 'POST', { revision }); onRestored(); }
    catch (e) { setError(e instanceof Error ? e.message : 'Restore failed.'); }
    finally { setBusy(false); }
  };
  const paths = [...new Set([...(snapshot?.artifacts ?? []).map(a => a.path), ...project.artifacts.map(a => a.path)])].sort();
  const before = file ? snapshot?.artifacts.find(a => a.path === file)?.content ?? '' : JSON.stringify(snapshot?.features ?? [], null, 2);
  const after = file ? project.artifacts.find(a => a.path === file)?.content ?? '' : JSON.stringify(project.features, null, 2);
  return <section className="ui-card panel"><h2>{tr('Version history', 'Cronologia versioni')}</h2>
    <p>{tr('Compare saved project revisions and restore an earlier snapshot.', 'Confronta le revisioni salvate e ripristina una versione precedente.')}</p>
    <select className="ui-input" aria-label="Project version" value={target} onChange={e => void choose(e.target.value)}>
      <option value="">{tr('Select a version', 'Seleziona una versione')}</option>
      {versions.map(v => <option key={v.revision} value={v.revision}>r{v.revision} · {v.stage} · {new Date(v.savedAt).toLocaleString()}</option>)}
    </select>
    {snapshot && <>
      <select className="ui-input" aria-label="Compare file" value={file} onChange={e => setFile(e.target.value)}>
        <option value="">{tr('Feature design', 'Disegno funzionalità')}</option>{paths.map(p => <option key={p}>{p}</option>)}
      </select>
      <details open><summary>{tr('Changes from snapshot to current', 'Modifiche dalla versione alla corrente')}</summary><pre>{comparison(before, after)}</pre></details>
      <Button variant="secondary" disabled={busy || busyWithAutopilot} onClick={() => void restore()}>{tr('Restore version', 'Ripristina versione')}</Button>
    </>}
    <VersionAssistant projectId={project.id} revision={revision} current={project} starting={snapshot}
      from={target ? Number(target) : null} versions={versions} italian={italian} blocked={busyWithAutopilot}
      onChanged={onRestored}/>
    {error && <p role="alert">{error}</p>}
  </section>;
}
