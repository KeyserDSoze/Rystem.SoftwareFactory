import { AnnotationBrowser } from './components/AnnotationBrowser';
import { ArtifactReview } from './components/ArtifactReview';
import { useCallback, useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { Button } from './components/ui/button';
import { Card } from './components/ui/card';
import { Input, Textarea } from './components/ui/input';
import { Icon } from './components/icons';
import { CopilotPanel, CopilotTools } from './components/CopilotPanel';
import { TeamPlanner } from './components/TeamPlanner';
import { TeamRoleCatalog } from './components/TeamRoleCatalog';
import { TeamPresets } from './components/TeamPresets';
import { ProjectTeamSettings, ProjectWorkWorkspace, VersionHistory } from './components/ProjectWorkWorkspace';
import { AiUsagePanel } from './components/AiUsage';
import { WorkerManager, JobEvidence } from './components/WorkerManager';
import { RepositoryImport, RepositoryPublish } from './components/RepositoryPanel';
import { ResearchPanel } from './components/ResearchPanel';
import { MergeWorkspace } from './components/MergeWorkspace';
import { DesignMergeWorkspace } from './components/DesignMergeWorkspace';
import { OAuthConnections } from './components/OAuthConnections';
import { CapabilityProbe } from './components/CapabilityProbe';
import { SemanticWorkspace } from './components/SemanticWorkspace';
import { ProjectPlatforms } from './components/ProjectPlatforms';
import { actionsFor, type Stage } from './lib/stages';
import { apiBase, normalizeApiBase, defaultSettings, download, request, tasks, type Autopilot, type PlanStep, type Feature, type Job, type Project, type Settings, type Stored, type Suite } from './lib/api';

type View = 'projects' | 'suites' | 'quality' | 'settings' | 'teams';
type Lang = 'en' | 'it';
type AutopilotOptions = { maxRepairs: number; maxAiCalls: number; autoApproveDesign: boolean;
  autoApproveScaffold: boolean; autoApplyTeamWork: boolean; choiceMode: string };
const initialAutopilotOptions: AutopilotOptions = { maxRepairs: 2, maxAiCalls: 100, autoApproveDesign: true,
  autoApproveScaffold: true, autoApplyTeamWork: true, choiceMode: 'off' };
const words = {
  en: {
    workspace: 'Workspace', projects: 'Projects', suites: 'Software suites', quality: 'Quality & tests', settings: 'Settings', teams: 'AI teams',
    overview: 'Overview', newProject: 'New project', hero: 'From idea to tested software.',
    intro: 'Design features, generate project scaffolds and build with a guided, test-driven workflow.',
    start: 'Create project', workflow: 'Workflow', design: 'Design', script: 'Scaffold', build: 'Build & verify',
    portfolio: 'Project workspace', empty: 'No projects yet', emptyText: 'Create a project to start mapping its features and requirements.',
    connection: 'Connection', token: 'Admin access token', connect: 'Connect', connected: 'Connected', offline: 'Not connected',
    name: 'Name', brief: 'Project brief', platforms: 'Platforms', cancel: 'Cancel', create: 'Create',
    back: 'Back to projects', run: 'Run autopilot', approveDesign: 'Approve design', approveScript: 'Approve scaffold',
    verify: 'Queue verification', archive: 'Download archive', features: 'Features', artifacts: 'Artifacts',
    evidence: 'Test evidence', noEvidence: 'No verification jobs yet.', ai: 'AI routing', save: 'Save settings',
    integrations: 'Integrations', routes: 'Task routes', roles: 'Team roles', language: 'Language',
    replicas: 'Settings replicas', import: 'Import', export: 'Export', target: 'Repository or file ID',
    newSuite: 'New suite', noSuites: 'No software suites yet', suiteHelp: 'Group related software projects in a suite.',
    select: 'Select a project', add: 'Add', remove: 'Remove', refresh: 'Refresh', none: 'None', review: 'Review',
    settingsHelp: 'Configure model integrations, ordered fallbacks and the roles used by each task.',
    secretHelp: 'Secret IDs refer to credentials configured on the server. Keys are never stored here.',
    qualityHelp: 'Inspect verification jobs and evidence for a project.', suite: 'Suite', noSuite: 'No suite',
    stages: ['Design', 'Scaffold', 'Tests', 'Implementation', 'Review']
  },
  it: {
    workspace: 'Area di lavoro', projects: 'Progetti', suites: 'Suite software', quality: 'Qualità e test', settings: 'Impostazioni', teams: 'Squadre AI',
    overview: 'Panoramica', newProject: 'Nuovo progetto', hero: 'Dall’idea al software verificato.',
    intro: 'Progetta le funzionalità, genera la struttura e sviluppa con un flusso guidato basato sui test.',
    start: 'Crea progetto', workflow: 'Flusso di lavoro', design: 'Progettazione', script: 'Struttura', build: 'Sviluppo e verifica',
    portfolio: 'Area progetti', empty: 'Nessun progetto', emptyText: 'Crea un progetto per definire funzionalità e requisiti.',
    connection: 'Connessione', token: 'Token di accesso amministratore', connect: 'Connetti', connected: 'Connesso', offline: 'Non connesso',
    name: 'Nome', brief: 'Descrizione del progetto', platforms: 'Piattaforme', cancel: 'Annulla', create: 'Crea',
    back: 'Torna ai progetti', run: 'Avvia autopilot', approveDesign: 'Approva progetto', approveScript: 'Approva struttura',
    verify: 'Accoda verifica', archive: 'Scarica archivio', features: 'Funzionalità', artifacts: 'File generati',
    evidence: 'Evidenze dei test', noEvidence: 'Nessuna verifica registrata.', ai: 'Routing AI', save: 'Salva impostazioni',
    integrations: 'Integrazioni', routes: 'Percorsi per task', roles: 'Ruoli del team', language: 'Lingua',
    replicas: 'Repliche impostazioni', import: 'Importa', export: 'Esporta', target: 'Repository o ID file',
    newSuite: 'Nuova suite', noSuites: 'Nessuna suite software', suiteHelp: 'Raggruppa progetti software correlati in una suite.',
    select: 'Seleziona un progetto', add: 'Aggiungi', remove: 'Rimuovi', refresh: 'Aggiorna', none: 'Nessuno', review: 'Revisione',
    settingsHelp: 'Configura integrazioni, modelli di riserva e ruoli per ogni task.',
    secretHelp: 'Gli ID rimandano alle credenziali sul server. Le chiavi non vengono salvate qui.',
    qualityHelp: 'Consulta verifiche ed evidenze del progetto.', suite: 'Suite', noSuite: 'Nessuna suite',
    stages: ['Progettazione', 'Struttura', 'Test', 'Implementazione', 'Revisione']
  }
};
const platformOptions = ['dotnet', 'react', 'ios', 'android', 'unreal', 'blender'];
const labels: Record<string, string> = { dotnet: '.NET 11', react: 'React', ios: 'iOS', android: 'Android', unreal: 'Unreal 5.9', blender: 'Blender' };
const stages: Stage[] = ['Draft', 'DesignReady', 'DesignApproved', 'ScriptReady', 'ScriptApproved', 'TestsReady', 'RedVerified', 'CodeReady', 'GreenVerified', 'Reviewed'];

function Pipeline({ labels }: { labels: string[] }) {
  return <div className="pipeline">{labels.map((label, i) => <div className="pipeline-step" key={label}>
    <span className="step-number">0{i + 1}</span><span>{label}</span>{i < labels.length - 1 && <Icon name="arrow" size={16}/>}
  </div>)}</div>;
}

function HeroArt() {
  return <svg className="hero-art" viewBox="0 0 310 200" fill="none" aria-hidden="true">
    <defs>
      <linearGradient id="face" x1="30" y1="0" x2="240" y2="200" gradientUnits="userSpaceOnUse"><stop stopColor="#c6c5ff"/><stop offset="1" stopColor="#7169e8"/></linearGradient>
      <linearGradient id="edge" x1="0" x2="1"><stop stopColor="#766be2"/><stop offset="1" stopColor="#4440a5"/></linearGradient>
      <pattern id="dots" width="18" height="18" patternUnits="userSpaceOnUse"><circle cx="2" cy="2" r="1" fill="#b9bbff" opacity=".3"/></pattern>
    </defs>
    <rect width="310" height="200" fill="url(#dots)"/>
    <g transform="translate(24 9)">
      {[70, 47, 24].map((y, i) => <g key={y} transform={`translate(0 ${y})`}>
        <path d="M37 53 130 9 230 51 136 99Z" fill="url(#face)" stroke="#d7d4ff" strokeOpacity=".8"/>
        <path d="m37 53 99 46 94-48v10l-94 49-99-47Z" fill="url(#edge)" stroke="#8d85f0"/>
        {i === 2 && <g stroke="#393285" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round">
          <path d="m111 49-13 9 16 6m25-26 16 6-14 9m-8-16-9 29"/>
          <path d="m70 52 13 5m89-15 12 5" opacity=".55"/>
        </g>}
      </g>)}
    </g>
    <g fill="#e1dcff"><circle cx="28" cy="47" r="3"/><circle cx="280" cy="126" r="3"/><path d="m267 24 2 6 6 2-6 2-2 6-2-6-6-2 6-2Z"/></g>
  </svg>;
}

function FeaturePlan({ id, italian }: { id: string; italian: boolean }) {
  const [plan, setPlan] = useState<{ id: string; name: string; dependsOn: string[]; flowIds: string[] }[] | null>(null);
  const [error, setError] = useState('');
  return <details onToggle={e => {
    if (e.currentTarget.open && !plan) void request<NonNullable<typeof plan>>('/projects/' + id + '/feature-plan')
      .then(setPlan).catch(e => setError(String(e)));
  }}><summary>{italian ? 'Ordine delle funzionalità e flussi' : 'Feature order and flows'}</summary>
    {error && <p role="alert">{error}</p>}
    <ol>{plan?.map(p => <li key={p.id}><strong>{p.name}</strong> · {p.id}
      <p>{p.dependsOn.join(', ') || '—'} · {p.flowIds.join(', ')}</p></li>)}</ol>
  </details>;
}

function FeatureTree({ items }: { items: Feature[] }) {
  return <ul className="feature-tree">{items.map(f => <li key={f.id}>
    <strong>{f.name}</strong><p>{f.description}</p>
    {f.dependsOn?.length ? <p>Dependencies · {f.dependsOn.join(', ')}</p> : null}
    {f.acceptanceCriteria?.length ? <ul>{f.acceptanceCriteria.map(c => <li key={c}>{c}</li>)}</ul> : null}
    {f.flows?.map(flow => <details key={flow.id}><summary>{flow.id} · {flow.description}</summary><ol>{flow.steps.map((step, i) => <li key={i}>{step}</li>)}</ol><p>{flow.expected}</p></details>)}
    {f.children.length > 0 && <FeatureTree items={f.children}/>}
  </li>)}</ul>;
}

function PriorityInput({ value, onChange, label }: { value: string; onChange: (value: string) => void; label: string }) {
  const [text, setText] = useState(value);
  return <Input aria-label={label} value={text} onChange={e => { setText(e.target.value); onChange(e.target.value); }} />;
}

function Modal({ title, children, onClose }: { title: string; children: ReactNode; onClose: () => void }) {
  useEffect(() => {
    const handler = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose(); };
    window.addEventListener('keydown', handler); return () => window.removeEventListener('keydown', handler);
  }, [onClose]);
  return <div className="modal-backdrop" onMouseDown={onClose}><section className="modal" role="dialog" aria-modal="true" aria-label={title} onMouseDown={e => e.stopPropagation()}>
    <div className="modal-head"><h2>{title}</h2><Button variant="ghost" size="sm" onClick={onClose} aria-label="Close">×</Button></div>{children}
  </section></div>;
}

export default function App() {
  const [lang, setLang] = useState<Lang>(() => localStorage.getItem('factory-language') === 'it' ? 'it' : 'en');
  const t = words[lang];
  const [view, setView] = useState<View>('projects');
  const [focusedUsage, setFocusedUsage] = useState<string | null>(null);
  const [projects, setProjects] = useState<Stored<Project>[]>([]);
  const [suites, setSuites] = useState<Stored<Suite>[]>([]);
  const [selected, setSelected] = useState<Stored<Project> | null>(null);
  const [jobs, setJobs] = useState<Job[]>([]);
  const [autopilot, setAutopilot] = useState<Autopilot | null>(null);
  const [maxRepairs, setMaxRepairs] = useState(2);
  const [maxAiCalls, setMaxAiCalls] = useState(100);
  const [autoDesign, setAutoDesign] = useState(true);
  const [autoScaffold, setAutoScaffold] = useState(true);
  const [autoTeamWork, setAutoTeamWork] = useState(true);
  const [choiceMode, setChoiceMode] = useState('off');
  const [pilotPreferences, setPilotPreferences] = useState<Stored<AutopilotOptions> | null>(null);
  const [pilotPreferencesChanged, setPilotPreferencesChanged] = useState(false);
  const [workSelection, setWorkSelection] = useState('');
  const [plan, setPlan] = useState<PlanStep[]>([]);
  const [settings, setSettings] = useState<Stored<Settings>>({ value: structuredClone(defaultSettings), revision: 0 });
  const [connected, setConnected] = useState(false);
  const [token, setToken] = useState('');
  const [serverUrl, setServerUrl] = useState(() => { try { return apiBase(); } catch { return ''; } });
  const [copilotOpen, setCopilotOpen] = useState(false);
  const [checkpoints, setCheckpoints] = useState<{ projectRevision: number; task: string; roleId: string; round: number; completedAt: string;
    source?: { usageId: string; integrationId: string; model: string; provider: string } | null }[]>([]);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [busy, setBusy] = useState(false);
  const [modal, setModal] = useState<'project' | 'suite' | null>(null);
  const [name, setName] = useState('');
  const [brief, setBrief] = useState('');
  const [platforms, setPlatforms] = useState(['dotnet', 'react']);
  const [suiteId, setSuiteId] = useState('');
  const [qualityId, setQualityId] = useState('');
  const [replica, setReplica] = useState('github');
  const [target, setTarget] = useState('');
  const [artifactPath, setArtifactPath] = useState('');
  const [designEdit, setDesignEdit] = useState<string | null>(null);

  const perform = useCallback(async (action: () => Promise<void>) => {
    setBusy(true); setError(''); setNotice('');
    try { await action(); } catch (e) { setError(e instanceof Error ? e.message : 'Unexpected error.'); }
    finally { setBusy(false); }
  }, []);
  const load = useCallback(async () => {
    const [p, s, config] = await Promise.all([
      request<Stored<Project>[]>('/projects'), request<Stored<Suite>[]>('/suites'), request<Stored<Settings>>('/settings')
    ]);
    setProjects(p); setSuites(s); setSettings(config); setConnected(true);
  }, []);
  useEffect(() => {
    if (sessionStorage.getItem('factory-token')) void perform(load);
  }, [load, perform]);
  useEffect(() => { localStorage.setItem('factory-language', lang); document.documentElement.lang = lang; }, [lang]);
  const openProject = (p: Stored<Project>) => {
    setWorkSelection('');
    setSelected(p); setView('projects'); setArtifactPath(''); setDesignEdit(null); setAutopilot(null);
    void perform(async () => {
      const [j, pilot] = await Promise.all([request<Job[]>(`/projects/${p.value.id}/jobs`),
        request<Autopilot | null>(`/projects/${p.value.id}/autopilot`)]);
      setJobs(j); setAutopilot(pilot ?? null);
    });
  };
  const navigate = (next: View) => { setView(next); setSelected(null); setFocusedUsage(null); setError(''); setNotice(''); };
  const openModal = (type: 'project' | 'suite') => { setName(''); setBrief(''); setSuiteId(''); setPlatforms(['dotnet', 'react']); setModal(type); };
  const create = (e: FormEvent) => {
    e.preventDefault();
    void perform(async () => {
      if (!connected) throw new Error(t.token + ' · ' + t.connect);
      if (modal === 'suite') await request('/suites', 'POST', { name });
      else await request('/projects', 'POST', { name, brief, suiteId: suiteId || null, platforms });
      await load(); setModal(null);
    });
  };
  const action = (kind: string) => {
    if (!selected) return;
    void perform(async () => {
      if (kind === 'run') {
        const stage = selected.value.stage;
        const workKind = stage === 'Draft' ? 'design' : stage === 'DesignApproved' ? 'scaffold' :
          stage === 'ScriptApproved' ? 'tests' : stage === 'RedVerified' ? 'code' : 'review';
        const run = await request<Stored<import('./lib/api').ProjectWorkRun>>(`/projects/${selected.value.id}/work`, 'POST',
          { revision: selected.revision, kind: workKind, featureId: null });
        setWorkSelection(run.value.id); return;
      }
      const updated = await request<Stored<Project>>(`/projects/${selected.value.id}/${kind}`, 'POST', { revision: selected.revision });
      if (kind === 'verify') { setNotice(t.verify); }
      else { setDesignEdit(null); setSelected(updated); setProjects(old => old.map(p => p.value.id === updated.value.id ? updated : p)); }
      setJobs(await request<Job[]>(`/projects/${selected.value.id}/jobs`));
    });
  };
  const refreshProject = (id: string) => void perform(async () => {
    const [p, j] = await Promise.all([request<Stored<Project>>('/projects/' + id), request<Job[]>(`/projects/${id}/jobs`)]);
    setSelected(p); setJobs(j); setProjects(old => old.map(x => x.value.id === id ? p : x));
  });
  const selectedId = selected?.value.id;
  const setPilotOptions = (value: AutopilotOptions) => {
    setMaxRepairs(value.maxRepairs); setMaxAiCalls(value.maxAiCalls); setAutoDesign(value.autoApproveDesign);
    setAutoScaffold(value.autoApproveScaffold); setAutoTeamWork(value.autoApplyTeamWork); setChoiceMode(value.choiceMode);
  };
  useEffect(() => {
    setPilotPreferences(null); setPilotPreferencesChanged(false); setPilotOptions(initialAutopilotOptions);
    if (!selectedId || !connected) return;
    let active = true;
    void request<Stored<AutopilotOptions>>('/projects/' + selectedId + '/autopilot/preferences').then(p => {
      if (active && p?.value && typeof p.value.maxAiCalls === 'number') { setPilotPreferences(p); setPilotOptions(p.value); }
    }).catch(e => { if (active) setError(e instanceof Error ? e.message : 'Preferences unavailable.'); });
    const changed = (event: Event) => {
      if ((event as CustomEvent<string>).detail === selectedId) setPilotPreferencesChanged(true);
    };
    window.addEventListener('factory-autopilot-preferences-changed', changed);
    return () => { active = false; window.removeEventListener('factory-autopilot-preferences-changed', changed); };
  }, [selectedId, connected]);
  const savePilotPreferences = () => {
    if (!selectedId || !pilotPreferences) return;
    void perform(async () => {
      const value: AutopilotOptions = { maxRepairs, maxAiCalls, autoApproveDesign: autoDesign,
        autoApproveScaffold: autoScaffold, autoApplyTeamWork: autoTeamWork, choiceMode };
      const saved = await request<Stored<AutopilotOptions>>('/projects/' + selectedId + '/autopilot/preferences',
        'PUT', { value, revision: pilotPreferences.revision });
      setPilotPreferences(saved); setPilotPreferencesChanged(false);
      setNotice(lang === 'it' ? 'Preferenze Autopilot salvate.' : 'Autopilot defaults saved.');
    });
  };
  const reloadPilotPreferences = () => {
    if (!selectedId || !window.confirm(lang === 'it' ? 'Scartare le modifiche locali e ricaricare?' : 'Discard local changes and reload?')) return;
    void perform(async () => {
      const saved = await request<Stored<AutopilotOptions>>('/projects/' + selectedId + '/autopilot/preferences');
      setPilotPreferences(saved); setPilotOptions(saved.value); setPilotPreferencesChanged(false);
    });
  };
  useEffect(() => {
    if (!selectedId || autopilot?.status !== 'running') return;
    const timer = window.setInterval(() => {
      void Promise.all([
        request<Stored<Project>>('/projects/' + selectedId),
        request<Job[]>(`/projects/${selectedId}/jobs`),
        request<Autopilot | null>(`/projects/${selectedId}/autopilot`)
      ]).then(([p, j, pilot]) => {
        setSelected(p); setJobs(j); setAutopilot(pilot ?? null);
        setProjects(old => old.map(x => x.value.id === selectedId ? p : x));
      }).catch(e => setError(e instanceof Error ? e.message : 'Refresh failed.'));
    }, 5000);
    return () => window.clearInterval(timer);
  }, [selectedId, autopilot?.status]);
  useEffect(() => {
    if (!selectedId || !connected) { setCheckpoints([]); setPlan([]); return; }
    let active = true;
    void request<typeof checkpoints>('/projects/' + selectedId + '/checkpoints')
      .then(x => { if (active) setCheckpoints(x); }).catch(() => { if (active) setCheckpoints([]); });
    void request<PlanStep[]>('/projects/' + selectedId + '/autopilot/plan')
      .then(x => { if (active) setPlan(x); }).catch(() => { if (active) setPlan([]); });
    return () => { active = false; };
  }, [selectedId, selected?.revision, connected]);
  const toggleAutopilot = () => {
    if (!selected) return;
    const running = autopilot?.status === 'running' || autopilot?.status === 'waiting';
    if (!running && !window.confirm('Start autopilot with the selected approval settings? AI calls and verification jobs may incur costs.')) return;
    void perform(async () => {
      const pilot = await request<Autopilot>(`/projects/${selected.value.id}/autopilot/${running ? 'stop' : 'start'}`,
        'POST', running ? {} : { maxRepairs, maxAiCalls, autoApproveDesign: autoDesign, autoApproveScaffold: autoScaffold,
          useTeamWorkflow: true, autoApplyTeamWork: autoTeamWork, choiceMode });
      setAutopilot(pilot);
    });
  };
  const resumeAutopilot = () => {
    if (!selected) return;
    void perform(async () => setAutopilot(await request<Autopilot>(`/projects/${selected.value.id}/autopilot/resume`, 'POST', {})));
  };
  const saveSettings = () => void perform(async () => {
    const result = await request<Stored<Settings>>('/settings', 'PUT', settings);
    setSettings(result); setLang(result.value.language === 'it' ? 'it' : 'en'); setNotice(t.save);
  });
  const editSettings = (value: Settings) => setSettings(s => ({ ...s, value }));
  const replicaAction = (operation: 'import' | 'export') => {
    if (!window.confirm(operation === 'export' ? 'Overwrite the remote settings file?' : 'Replace local settings with the remote copy?')) return;
    void perform(async () => {
      const result = await request<Stored<Settings> | undefined>(`/settings/${replica}/${operation}`, 'POST', { target, revision: settings.revision });
      if (operation === 'import' && result) setSettings(result);
      setNotice(operation === 'import' ? t.import : t.export);
    });
  };
  const nav = [{ key: 'projects' as const, icon: 'grid', label: t.projects }, { key: 'suites' as const, icon: 'layers', label: t.suites },
    { key: 'teams' as const, icon: 'users', label: t.teams },
    { key: 'quality' as const, icon: 'flask', label: t.quality }, { key: 'settings' as const, icon: 'settings', label: t.settings }];
  const project = selected?.value;
  const actionName = project ? actionsFor(project.stage)[0] : undefined;
  const actionLabel = actionName === 'run' ? (lang === 'it' ? 'Avvia lavoro della squadra' : 'Start team work') : actionName === 'approve-design' ? t.approveDesign :
    actionName === 'approve-script' ? t.approveScript : t.verify;

  return <div className="app-shell">
    <aside className="sidebar">
      <div className="brand"><div className="brand-mark"><Icon name="layers" size={26}/></div><div><strong>Rystem</strong><span>Software Factory</span></div></div>
      <div className="nav-caption">{t.workspace}</div>
      <nav>{nav.map(n => <button key={n.key} className={view === n.key ? 'nav-item active' : 'nav-item'} onClick={() => navigate(n.key)}>
        <Icon name={n.icon}/><span>{n.label}</span>
      </button>)}</nav>
      <div className="sidebar-bottom"><div className="sidebar-line"/><span className="version">RYSTEM · FACTORY</span><span className="side-status"><i className={connected ? 'dot on' : 'dot'}/>{connected ? t.connected : t.offline}</span></div>
    </aside>
    <main className="main">
      <header className="topbar"><div className="breadcrumbs">{t.workspace}<span>/</span><strong>{nav.find(n => n.key === view)?.label}</strong></div>
        <div className="top-actions"><select aria-label={t.language} value={lang} onChange={e => setLang(e.target.value as Lang)}><option value="en">EN</option><option value="it">IT</option></select>
          <Button variant="secondary" size="sm" onClick={() => setCopilotOpen(x => !x)} aria-expanded={copilotOpen}><Icon name="spark" size={16}/> Copilot</Button>
          <Button variant="secondary" size="sm" onClick={() => navigate('settings')}><i className={connected ? 'dot on' : 'dot'}/>{connected ? t.connected : t.connection}</Button></div>
      </header>
      <div className="content">
        {error && <div role="alert" className="alert error">{error}</div>}
        {notice && <div role="status" className="alert">{notice}</div>}
        {view === 'projects' && !project && <>
          <div className="page-heading"><div><div className="eyebrow">{t.overview}</div><h1>Software Factory</h1></div>
            <Button onClick={() => openModal('project')}><Icon name="plus" size={18}/>{t.newProject}</Button></div>
          <section className="hero"><div className="hero-copy"><div className="hero-tag"><Icon name="spark" size={15}/> AUTOPILOT</div>
            <h2>{t.hero}</h2><p>{t.intro}</p><Pipeline labels={[t.design, t.script, t.build]}/></div><HeroArt/></section>
          <p><a href={import.meta.env.BASE_URL + 'install.html'}>{lang === 'it' ? 'Installa Software Factory sul PC' : 'Install Software Factory on this computer'} →</a></p>
          {connected && <RepositoryImport italian={lang === 'it'} suites={suites} onImported={p => {
            setProjects(old => [...old, p]); openProject(p);
          }}/>}
          <div className="section-heading"><div><div className="eyebrow">{t.workspace}</div><h2>{t.portfolio}</h2></div>
            <span className="count">{projects.length}</span></div>
          {projects.length === 0 ? <Card className="empty"><div className="empty-icon"><Icon name="folder" size={27}/></div>
            <h3>{t.empty}</h3><p>{t.emptyText}</p><Button variant="secondary" onClick={() => openModal('project')}><Icon name="plus" size={17}/>{t.start}</Button></Card>
            : <div className="project-grid">{projects.map(p => <button className="project-card" key={p.value.id} onClick={() => openProject(p)}>
              <div className="project-card-top"><span className="small-icon"><Icon name="code"/></span><span className="pill">{p.value.stage}</span></div>
              <h3>{p.value.name}</h3><p>{p.value.brief}</p><div className="tags">{p.value.platforms.map(x => <span key={x}>{labels[x]}</span>)}</div>
            </button>)}</div>}
        </>}
        {view === 'projects' && project && selected && <>
          <Button variant="ghost" size="sm" onClick={() => setSelected(null)}>← {t.back}</Button>
          <div className="page-heading"><div><div className="eyebrow">{project.stage}</div><h1>{project.name}</h1></div>
            <Button variant="secondary" disabled={busy || project.stage === 'Draft'} onClick={() => void perform(() => download(project.id))}><Icon name="download" size={17}/>{t.archive}</Button></div>
          <p className="lead">{project.brief}</p>
          <RepositoryPublish project={project} revision={selected.revision} italian={lang === 'it'}/>
          <Card className="panel"><div className="section-heading"><h2>{t.workflow}</h2><span className="pill">{project.stage}</span></div>
            <Pipeline labels={t.stages}/><div className="action-row">
              {actionName && autopilot?.status !== 'running' && <Button disabled={busy} onClick={() => action(actionName === 'run' ? 'run' : actionName)}><Icon name={actionName === 'verify' ? 'flask' : 'spark'} size={17}/>{actionLabel}</Button>}
              <Button variant="secondary" disabled={busy} onClick={() => refreshProject(project.id)}>{t.refresh}</Button>
              {jobs.some(j => j.status === 'failed' && j.projectRevision === selected.revision) && autopilot?.status !== 'running' &&
                <Button variant="secondary" disabled={busy} onClick={() => action('repair')}>Repair with AI</Button>}
            </div>
            {project.stage !== 'Reviewed' && <div className="action-row">
              {autopilot?.status !== 'running' && <label>Maximum automatic repairs
                <select className="ui-input" value={maxRepairs} onChange={e => setMaxRepairs(Number(e.target.value))}>
                  {[0, 1, 2, 3, 4, 5].map(n => <option key={n}>{n}</option>)}
                </select></label>}
              {autopilot?.status !== 'running' && autopilot?.status !== 'waiting' && <>
                <label>{lang === 'it' ? 'Limite chiamate AI' : 'AI call limit'}<Input type="number" min={1} max={1000} value={maxAiCalls} onChange={e => setMaxAiCalls(Number(e.target.value))}/></label>
                <label className="check-label"><input type="checkbox" checked={autoDesign} onChange={e => setAutoDesign(e.target.checked)}/>{lang === 'it' ? 'Approva progetto automaticamente' : 'Auto-approve design'}</label>
                <label className="check-label"><input type="checkbox" checked={autoScaffold} onChange={e => setAutoScaffold(e.target.checked)}/>{lang === 'it' ? 'Approva struttura automaticamente' : 'Auto-approve scaffold'}</label>
                <label className="check-label"><input type="checkbox" checked={autoTeamWork} onChange={e => setAutoTeamWork(e.target.checked)}/>{lang === 'it' ? 'Applica le proposte approvate dal capo progetto' : 'Apply proposals approved by the project manager'}</label>
                <label>{lang === 'it' ? 'Scelte utente' : 'User choices'}
                  <select className="ui-input" aria-label={lang === 'it' ? 'Scelte Autopilot' : 'Autopilot user choices'} value={choiceMode} onChange={e => setChoiceMode(e.target.value)}>
                    <option value="off">{lang === 'it' ? 'Automatiche' : 'Automatic'}</option>
                    <option value="before-apply">{lang === 'it' ? 'Prima di applicare' : 'Before applying'}</option>
                    <option value="loop">{lang === 'it' ? 'A ogni ciclo' : 'Each review round'}</option>
                  </select></label>
                <Button variant="secondary" disabled={busy || !pilotPreferences} onClick={savePilotPreferences}>
                  {lang === 'it' ? 'Salva preferenze Autopilot' : 'Save autopilot defaults'}</Button>
                <Button variant="ghost" disabled={busy || !pilotPreferences} onClick={reloadPilotPreferences}>
                  {lang === 'it' ? 'Ricarica preferenze' : 'Reload defaults'}</Button>
                {pilotPreferencesChanged && <span role="status">{lang === 'it' ? 'Preferenze aggiornate da Copilot. Ricarica per vederle.' : 'Copilot updated the defaults. Reload to review them.'}</span>}
              </>}
              <Button variant="secondary" disabled={busy} onClick={toggleAutopilot}>
                {autopilot?.status === 'running' || autopilot?.status === 'waiting' ? 'Stop automatic mode' : 'Start full autopilot'}
              </Button>
              {(autopilot?.status === 'stopped' || autopilot?.status === 'failed' || autopilot?.status === 'waiting') &&
                <Button variant="secondary" disabled={busy} onClick={resumeAutopilot}>{lang === 'it' ? 'Riprendi' : 'Resume'}</Button>}
              {autopilot && <span className="pill">{autopilot.status} · {autopilot.repairs}/{autopilot.maxRepairs}</span>}
            </div>}
            {autopilot?.message && <p>{autopilot.message}</p>}
            <details><summary>{lang === 'it' ? 'Piano delle squadre' : 'Team execution plan'}</summary>
              {plan.map(p => <p key={p.task}>{p.task} · {p.roles.join(' → ') || 'default'} · {p.rounds} × · {p.calls} AI</p>)}</details>
            <details><summary>{lang === 'it' ? 'Checkpoint delle chiamate AI' : 'AI call checkpoints'} · {checkpoints.length}</summary>
              {checkpoints.map((c, i) => <p key={i}>{c.task} · {c.roleId} · {c.round} · r{c.projectRevision} · {new Date(c.completedAt).toLocaleString()}<br/>
                <small>{c.source
                  ? c.source.integrationId + ' · ' + c.source.model + ' · ' + c.source.provider
                  : lang === 'it' ? 'Origine non disponibile' : 'Source unavailable'}</small>
                {c.source && <Button variant="ghost" size="sm" onClick={() => {
                  navigate('settings'); setFocusedUsage(c.source!.usageId);
                }}>{lang === 'it' ? 'Vedi utilizzo' : 'View usage'}</Button>}</p>)}</details>
          </Card>
          <ResearchPanel key={project.id} projectId={project.id} italian={lang === 'it'}/>
          <SemanticWorkspace key={project.id} project={project} revision={selected.revision} configured={!!settings.value.embeddingIntegrationId} italian={lang === 'it'}/>
          <ProjectWorkWorkspace project={project} revision={selected.revision} italian={lang === 'it'} running={autopilot?.status === 'running'} requestedRun={workSelection}
            onApplied={() => refreshProject(project.id)}/>
          {['Draft', 'DesignReady', 'DesignApproved'].includes(project.stage) && project.artifacts.length === 0 &&
            <ProjectPlatforms key={project.id + ':' + selected.revision} project={project} revision={selected.revision} italian={lang === 'it'}
              blocked={autopilot?.status === 'running' || autopilot?.status === 'waiting'} onChanged={() => refreshProject(project.id)}/>}
          {['DesignReady', 'DesignApproved'].includes(project.stage) && project.artifacts.length === 0 &&
            <DesignMergeWorkspace project={project} revision={selected.revision} italian={lang === 'it'}
              blocked={autopilot?.status === 'running' || autopilot?.status === 'waiting'}
              onOpen={p => { setProjects(old => old.some(x => x.value.id === p.value.id) ? old : [...old, p]); openProject(p); }}
              onChanged={() => { void perform(load); refreshProject(project.id); }}/>}
          <MergeWorkspace project={project} revision={selected.revision} italian={lang === 'it'}
            blocked={autopilot?.status === 'running' || autopilot?.status === 'waiting'}
            onOpen={p => { setProjects(old => old.some(x => x.value.id === p.value.id) ? old : [...old, p]); openProject(p); }}
            onChanged={() => { void perform(load); refreshProject(project.id); }}/>
          <VersionHistory project={project} revision={selected.revision} italian={lang === 'it'}
            busyWithAutopilot={autopilot?.status === 'running' || autopilot?.status === 'waiting'} onRestored={() => refreshProject(project.id)}/>
          {project.features.length > 0 && <Card className="panel"><h2>{t.features}</h2><FeatureTree items={project.features}/>
            <FeaturePlan key={project.id + ':' + selected.revision} id={project.id} italian={lang === 'it'}/>
            {project.stage === 'DesignReady' && (designEdit === null
              ? <Button variant="secondary" onClick={() => setDesignEdit(JSON.stringify(project.features, null, 2))}>Edit design</Button>
              : <><Textarea aria-label="Feature design JSON" value={designEdit} onChange={e => setDesignEdit(e.target.value)}/>
                <div className="action-row"><Button disabled={busy} onClick={() => void perform(async () => {
                  const features = JSON.parse(designEdit) as Feature[];
                  const updated = await request<Stored<Project>>(`/projects/${project.id}/design`, 'POST', { revision: selected.revision, features });
                  setSelected(updated); setProjects(old => old.map(p => p.value.id === project.id ? updated : p)); setDesignEdit(null);
                })}>Save design</Button><Button variant="secondary" onClick={() => setDesignEdit(null)}>{t.cancel}</Button></div></>)}
          </Card>}
          <Card className="panel"><h2>{t.evidence}</h2>{jobs.length ? jobs.map(j => <JobEvidence key={j.id} job={j} italian={lang === 'it'}/>) : <p>{t.noEvidence}</p>}</Card>
          <AnnotationBrowser key={project.id} projectId={project.id}
            paths={project.artifacts.map(a => a.path)} italian={lang === 'it'} onArtifact={path => {
              setArtifactPath(path); document.getElementById('project-artifacts')?.scrollIntoView({ behavior: 'smooth' });
            }}/>
          {project.artifacts.length > 0 && <Card id="project-artifacts" className="panel"><h2>{t.artifacts}</h2><select className="ui-input" value={artifactPath} onChange={e => setArtifactPath(e.target.value)}>
            <option value="">{t.select}</option>{project.artifacts.map(a => <option key={a.path}>{a.path}</option>)}</select>
            {artifactPath && project.artifacts.some(a => a.path === artifactPath) &&
              <ArtifactReview key={project.id + ':' + artifactPath} projectId={project.id} projectRevision={selected.revision}
                path={artifactPath} content={project.artifacts.find(a => a.path === artifactPath)!.content} italian={lang === 'it'}/>}</Card>}
          {project.review && <Card className="panel"><h2>{t.review}</h2><pre>{project.review}</pre></Card>}
        </>}
        {view === 'suites' && <>
          <div className="page-heading"><div><div className="eyebrow">{t.workspace}</div><h1>{t.suites}</h1></div><Button onClick={() => openModal('suite')}><Icon name="plus" size={18}/>{t.newSuite}</Button></div>
          <p className="lead">{t.suiteHelp}</p>
          {suites.length ? suites.map(s => <Card className="panel" key={s.value.id}><h2>{s.value.name}</h2>
            {projects.filter(p => p.value.suiteId === s.value.id).map(p => <Button variant="ghost" key={p.value.id} onClick={() => openProject(p)}>{p.value.name} →</Button>)}</Card>)
            : <Card className="empty"><div className="empty-icon"><Icon name="layers" size={26}/></div><h3>{t.noSuites}</h3></Card>}
        </>}
        {view === 'quality' && <>
          <div className="page-heading"><div><div className="eyebrow">{t.workspace}</div><h1>{t.quality}</h1></div></div><p className="lead">{t.qualityHelp}</p>
          <Card className="panel"><label>{t.select}<select className="ui-input" value={qualityId} onChange={e => {
            const id = e.target.value; setQualityId(id); setJobs([]);
            if (id) void perform(async () => setJobs(await request<Job[]>(`/projects/${id}/jobs`)));
          }}><option value="">{t.select}</option>{projects.map(p => <option value={p.value.id} key={p.value.id}>{p.value.name}</option>)}</select></label>
          {qualityId && (jobs.length ? jobs.map(j => <JobEvidence key={j.id} job={j} italian={lang === 'it'}/>) : <p>{t.noEvidence}</p>)}</Card>
        </>}
        {view === 'teams' && <>
          <div className="page-heading"><div><div className="eyebrow">{t.workspace}</div><h1>{t.teams}</h1></div>
            <Button disabled={busy || !connected} onClick={saveSettings}>{t.save}</Button></div>
          <Card className="panel"><TeamRoleCatalog value={settings.value} onChange={editSettings} italian={lang === 'it'} connected={connected}/></Card>
          <Card className="panel"><h2>{t.roles}</h2>
            {settings.value.roles.map((role, i) => <div className="team-card" key={i}>
              <label>ID<Input value={role.id} onChange={e => editSettings({ ...settings.value, roles: settings.value.roles.map((r, n) => n === i ? { ...r, id: e.target.value } : r) })}/></label>
              <label className="check-label"><input type="checkbox" checked={role.includeInDefaultSquads ?? true} onChange={e =>
                editSettings({ ...settings.value, roles: settings.value.roles.map((r, n) => n === i ? { ...r, includeInDefaultSquads: e.target.checked } : r) })}/>
                {lang === 'it' ? 'Includi nei gruppi predefiniti' : 'Include in default groups'}</label>
              <label>Task<select className="ui-input" value={role.task} onChange={e => editSettings({ ...settings.value, roles: settings.value.roles.map((r, n) => n === i ? { ...r, task: e.target.value } : r) })}>
                {tasks.map(task => <option key={task}>{task}</option>)}</select></label>
              <label>{lang === 'it' ? 'Istruzioni' : 'Instructions'}<Textarea value={role.instructions} onChange={e => editSettings({ ...settings.value, roles: settings.value.roles.map((r, n) => n === i ? { ...r, instructions: e.target.value } : r) })}/></label>
              <label>{lang === 'it' ? 'Modelli in ordine' : 'Model priority'}<PriorityInput label="Role models" value={(role.targets ?? []).map(x => x.integrationId).join(', ')}
                onChange={text => editSettings({ ...settings.value, roles: settings.value.roles.map((r, n) => n === i ? { ...r, targets: text.split(',').map(x => x.trim()).filter(Boolean).map(integrationId => ({ integrationId })) } : r) })}/></label>
              <Button variant="ghost" size="sm" onClick={() => editSettings({ ...settings.value, roles: settings.value.roles.filter((_, n) => n !== i) })}>{t.remove}</Button>
            </div>)}
            <Button variant="secondary" size="sm" onClick={() => editSettings({ ...settings.value, roles: [...settings.value.roles, { id: '', instructions: '', task: 'analysis' }] })}>{t.add}</Button>
          </Card>
          <Card className="panel"><TeamPlanner value={settings.value} italian={lang === 'it'} onChange={editSettings}/></Card>
          <ProjectTeamSettings value={settings.value} italian={lang === 'it'} onChange={editSettings}/>
          <TeamPresets value={settings.value} italian={lang === 'it'} onChange={editSettings}/>
        </>}
        {view === 'settings' && <>
          {connected && <WorkerManager italian={lang === 'it'}/>}
          <div className="page-heading"><div><div className="eyebrow">{t.workspace}</div><h1>{t.settings}</h1></div></div>
          <Card className="panel"><h2>{t.connection}</h2><form className="inline-form" onSubmit={e => {
            e.preventDefault(); void perform(async () => {
              const base = normalizeApiBase(serverUrl);
              setConnected(false); sessionStorage.setItem('factory-api-base', base);
              sessionStorage.setItem('factory-token-base', base);
              sessionStorage.setItem('factory-token', token); await load();
            });
          }}>
            <label>{lang === 'it' ? 'URL API (vuoto per stesso server)' : 'API URL (empty for same server)'}
              <Input type="url" placeholder="https://factory.example.com" value={serverUrl} onChange={e => setServerUrl(e.target.value)}/></label>
            <label>{t.token}<Input type="password" autoComplete="off" value={token} onChange={e => setToken(e.target.value)} required/></label>
            <Button disabled={busy}>{t.connect}</Button></form></Card>
          <Card className="panel"><div className="section-heading"><div><h2>{t.ai}</h2><p>{t.settingsHelp}</p></div><Button disabled={busy || !connected} onClick={saveSettings}>{t.save}</Button></div>
            <h3>{t.integrations}</h3><p>{t.secretHelp}</p>
            {settings.value.integrations.map((i, index) => <div className="settings-row" key={index}>
              {(['id', 'baseUrl', 'model', 'secretId'] as const).map(field => <label key={field}>{field}<Input value={i[field]} onChange={e => editSettings({ ...settings.value, integrations: settings.value.integrations.map((x, k) => k === index ? { ...x, [field]: e.target.value } : x) })}/></label>)}
              <label>Provider<select className="ui-input" value={i.provider ?? 'openai-compatible'} onChange={e => editSettings({ ...settings.value, integrations: settings.value.integrations.map((x, k) => k === index ? { ...x, provider: e.target.value } : x) })}>
                <option value="openai-compatible">OpenAI compatible</option><option value="azure-openai">Azure OpenAI</option><option value="github-models">GitHub Models</option></select></label>
              <label className="check-label"><input type="checkbox" checked={i.nativeTools ?? false} onChange={e => editSettings({ ...settings.value,
                integrations: settings.value.integrations.map((x, k) => k === index ? { ...x, nativeTools: e.target.checked } : x) })}/>
                {lang === 'it' ? 'Tool calling nativo' : 'Native tool calling'}</label>
              <label className="check-label"><input type="checkbox" checked={i.streamingTools ?? false} onChange={e => editSettings({ ...settings.value,
                integrations: settings.value.integrations.map((x, k) => k === index ? { ...x, streamingTools: e.target.checked } : x) })}/>
                {lang === 'it' ? 'Streaming strumenti nativo' : 'Native tool streaming'}</label>
              <label>{lang === 'it' ? 'Modello embedding' : 'Embedding model'}<Input value={i.embeddingModel ?? ''} onChange={e => editSettings({ ...settings.value, integrations: settings.value.integrations.map((x, k) => k === index ? { ...x, embeddingModel: e.target.value || null } : x) })}/></label>
              {(['tokenizerEncoding', 'embeddingTokenizerEncoding'] as const).map(field => <label key={field}>
                {field === 'tokenizerEncoding' ? lang === 'it' ? 'Tokenizer chat' : 'Chat tokenizer' : lang === 'it' ? 'Tokenizer embedding' : 'Embedding tokenizer'}
                <select className="ui-input" value={i[field] ?? ''} onChange={e => editSettings({ ...settings.value,
                  integrations: settings.value.integrations.map((x, k) => k === index ? { ...x, [field]: e.target.value || null } : x) })}>
                  <option value="">{lang === 'it' ? 'Automatico' : 'Automatic'}</option>
                  <option value="o200k_base">o200k_base</option><option value="cl100k_base">cl100k_base</option>
                  <option value="characters">{lang === 'it' ? 'Stima di fallback' : 'Fallback estimate'}</option>
                </select></label>)}
              <label>API version (Azure)<Input value={i.apiVersion ?? ''} onChange={e => editSettings({ ...settings.value, integrations: settings.value.integrations.map((x, k) => k === index ? { ...x, apiVersion: e.target.value } : x) })}/></label>
              {(['maxRetries', 'maxInputTokens', 'maxOutputTokens', 'inputPricePerMillion', 'outputPricePerMillion', 'embeddingPricePerMillion'] as const).map(field => <label key={field}>{field}
                <Input type="number" min={0} step="any" value={i[field] ?? ''} onChange={e => editSettings({ ...settings.value,
                  integrations: settings.value.integrations.map((x, k) => k === index ? { ...x, [field]: e.target.value === '' ? (field === 'maxRetries' ? 0 : null) : Number(e.target.value) } : x) })}/></label>)}
              <Button variant="ghost" size="sm" onClick={() => editSettings({ ...settings.value, integrations: settings.value.integrations.filter((_, k) => k !== index) })}>{t.remove}</Button>
            </div>)}
            <Button variant="secondary" size="sm" onClick={() => editSettings({ ...settings.value, integrations: [...settings.value.integrations, { id: '', baseUrl: 'https://api.openai.com/v1', model: '', secretId: '' }] })}><Icon name="plus" size={15}/>{t.add}</Button>
            <CapabilityProbe integrations={settings.value.integrations} revision={settings.revision} italian={lang === 'it'} connected={connected}/>
            <h3>{lang === 'it' ? 'Contesto semantico' : 'Semantic context'}</h3>
            <label>{lang === 'it' ? 'Integrazione embedding' : 'Embedding integration'}<select className="ui-input" value={settings.value.embeddingIntegrationId ?? ''} onChange={e => editSettings({ ...settings.value, embeddingIntegrationId: e.target.value || null, useSemanticContext: e.target.value ? settings.value.useSemanticContext : false })}>
              <option value="">{lang === 'it' ? 'Nessuna' : 'None'}</option>
              {settings.value.integrations.filter(i => i.embeddingModel && i.id).map(i => <option key={i.id} value={i.id}>{i.id}</option>)}
            </select></label>
            <label className="check-label"><input type="checkbox" disabled={!settings.value.embeddingIntegrationId} checked={settings.value.useSemanticContext ?? false}
              onChange={e => editSettings({ ...settings.value, useSemanticContext: e.target.checked })}/>
              {lang === 'it' ? 'Usa ricerca semantica nei task AI (può inviare query al provider e generare costi)' : 'Use semantic search in AI tasks (may send queries to the provider and incur costs)'}</label>
            <h3>{t.routes}</h3><p>Integration IDs in priority order, separated by commas.</p>
            {tasks.map(task => <label className="route-row" key={task}><span>{task}</span><PriorityInput key={task + settings.revision} label={task + ' AI priority'} value={(settings.value.routes[task] ?? []).map(r => r.integrationId).join(', ')} onChange={text => editSettings({ ...settings.value, routes: { ...settings.value.routes, [task]: text.split(',').map(s => s.trim()).filter(Boolean).map(integrationId => ({ integrationId })) } })}/></label>)}
            <h3>{t.roles}</h3>{settings.value.roles.map((role, index) => <div className="role-row" key={index}>
              <label>{role.id}<Textarea value={role.instructions} onChange={e => editSettings({ ...settings.value, roles: settings.value.roles.map((r, k) => k === index ? { ...r, instructions: e.target.value } : r) })}/></label>
              <Button variant="ghost" size="sm" onClick={() => editSettings({ ...settings.value, roles: settings.value.roles.filter((_, k) => k !== index) })}>{t.remove}</Button>
            </div>)}
            <Button variant="secondary" size="sm" onClick={() => editSettings({ ...settings.value, roles: [...settings.value.roles, { id: '', instructions: '', task: 'brainstorm' }] })}>{t.add}</Button>
            {settings.value.roles.map((r, index) => <div className="role-fields" key={index}><Input aria-label="Role ID" value={r.id} onChange={e => editSettings({ ...settings.value, roles: settings.value.roles.map((x, k) => k === index ? { ...x, id: e.target.value } : x) })}/>
              <PriorityInput label="Role AI priority" value={(r.targets ?? []).map(t => t.integrationId).join(', ')} onChange={text => editSettings({ ...settings.value, roles: settings.value.roles.map((x, k) => k === index ? { ...x, targets: text.split(',').map(s => s.trim()).filter(Boolean).map(integrationId => ({ integrationId })) } : x) })}/>
              <select aria-label="Role task" className="ui-input" value={r.task} onChange={e => editSettings({ ...settings.value, roles: settings.value.roles.map((x, k) => k === index ? { ...x, task: e.target.value } : x) })}>{tasks.map(x => <option key={x}>{x}</option>)}</select></div>)}
            <TeamPlanner value={settings.value} italian={lang === 'it'} onChange={editSettings}/>
            <ProjectTeamSettings value={settings.value} italian={lang === 'it'} onChange={editSettings}/>
          <TeamPresets value={settings.value} italian={lang === 'it'} onChange={editSettings}/>
          </Card>
          <AiUsagePanel connected={connected} italian={lang === 'it'} focusedId={focusedUsage} onClearFocus={() => setFocusedUsage(null)}/>
          <CopilotTools connected={connected} italian={lang === 'it'} onSaved={() => {
            void perform(async () => setSettings(await request<Stored<Settings>>('/settings')));
          }}/>
          <OAuthConnections connected={connected} italian={lang === 'it'}/>
          <Card className="panel"><h2>{t.replicas}</h2><div className="inline-form"><select className="ui-input" value={replica} onChange={e => setReplica(e.target.value)}><option value="github">GitHub</option><option value="google">Google Drive</option><option value="onedrive">OneDrive</option></select>
            <Input placeholder={t.target} value={target} onChange={e => setTarget(e.target.value)}/>
            <Button variant="secondary" disabled={!connected || busy || !target} onClick={() => replicaAction('import')}>{t.import}</Button>
            <Button variant="secondary" disabled={!connected || busy || !target} onClick={() => replicaAction('export')}>{t.export}</Button></div></Card>
        </>}
      </div>
    </main>
    {copilotOpen && <CopilotPanel key={view + ':' + (selectedId ?? '') + ':' + qualityId}
      context={{ page: view === 'projects' && selectedId ? 'project' : view,
        projectId: view === 'projects' ? selectedId ?? null : view === 'quality' ? qualityId || null : null,
        artifactPath: view === 'projects' && artifactPath ? artifactPath : null }}
      connected={connected} italian={lang === 'it'} onClose={() => setCopilotOpen(false)} onProject={p => {
        setProjects(old => old.map(x => x.value.id === p.value.id ? p : x));
        if (selectedId === p.value.id) setSelected(p);
      }} onSettings={() => { void perform(async () => setSettings(await request<Stored<Settings>>('/settings'))); }}/>}
    {modal && <Modal title={modal === 'project' ? t.newProject : t.newSuite} onClose={() => setModal(null)}>
      <form onSubmit={create}><label>{t.name}<Input autoFocus required maxLength={120} value={name} onChange={e => setName(e.target.value)}/></label>
        {modal === 'project' && <><label>{t.brief}<Textarea required maxLength={12000} value={brief} onChange={e => setBrief(e.target.value)}/></label>
          <fieldset><legend>{t.platforms}</legend><div className="checks">{platformOptions.map(p => <label key={p}><input type="checkbox" checked={platforms.includes(p)} onChange={e => setPlatforms(e.target.checked ? [...platforms, p] : platforms.filter(x => x !== p))}/>{labels[p]}</label>)}</div></fieldset>
          <label>{t.suite}<select className="ui-input" value={suiteId} onChange={e => setSuiteId(e.target.value)}><option value="">{t.noSuite}</option>{suites.map(s => <option key={s.value.id} value={s.value.id}>{s.value.name}</option>)}</select></label></>}
        {error && <div role="alert" className="alert error">{error}</div>}
        <div className="modal-actions"><Button type="button" variant="secondary" onClick={() => setModal(null)}>{t.cancel}</Button><Button disabled={busy || (modal === 'project' && platforms.length === 0)}>{t.create}</Button></div>
      </form></Modal>}
  </div>;
}
