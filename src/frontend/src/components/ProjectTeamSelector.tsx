import { useEffect, useState } from 'react';
import { request, type ProjectTeamSelection, type ProjectWorkKind, type Settings, type Stored } from '../lib/api';
import { teamKinds } from './TeamPresets';
import { Button } from './ui/button';

export function ProjectTeamSelector({ projectId, italian, onSaved }: { projectId: string; italian: boolean; onSaved: () => void }) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [settings, setSettings] = useState<Settings | null>(null);
  const [stored, setStored] = useState<Stored<ProjectTeamSelection> | null>(null);
  const [ids, setIds] = useState<ProjectTeamSelection['presetIds']>({});
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [refresh, setRefresh] = useState(0);
  const [notice, setNotice] = useState('');
  useEffect(() => {
    let active = true;
    setError(''); setStored(null); setSettings(null);
    void Promise.all([request<Stored<Settings>>('/settings'), request<Stored<ProjectTeamSelection>>('/projects/' + projectId + '/team')])
      .then(([s, t]) => {
        if (!active) return;
        setSettings(s.value);
        if (t.value?.presetIds) { setStored(t); setIds(t.value.presetIds); }
      }).catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [projectId, refresh]);
  useEffect(() => {
    const changed = (event: Event) => {
      if ((event as CustomEvent<string>).detail !== projectId) return;
      if (JSON.stringify(ids) !== JSON.stringify(stored?.value.presetIds ?? {})) {
        setNotice(tr('Team selection changed in Copilot. Your draft is preserved. Reload to review the saved selection.',
          'La squadra è cambiata in Copilot. La bozza è conservata. Ricarica per vedere la selezione salvata.'));
      } else { setNotice(''); setRefresh(n => n + 1); }
      onSaved();
    };
    window.addEventListener('factory-team-selection-changed', changed);
    return () => window.removeEventListener('factory-team-selection-changed', changed);
  }, [projectId, ids, stored, onSaved, italian]);
  if (!settings?.projectTeamPresets?.length && !Object.keys(ids).length && !error) return null;
  const presets = settings?.projectTeamPresets ?? [];
  const invalid = Object.entries(ids).some(([kind, id]) => !presets.some(p => p.kind === kind && p.id === id));
  return <details className="team-card"><summary>{tr('Project team presets', 'Preset delle squadre del progetto')}</summary>
    <p>{tr('Choose a preset for each activity. Unselected activities use the global default. Existing runs keep their original lineup.',
      'Scegli un preset per attività. Le attività senza scelta usano il valore globale. Le esecuzioni esistenti mantengono la squadra originale.')}</p>
    {error && <p role="alert">{error}</p>}
    {notice && <p role="status">{notice}</p>}
    {teamKinds.map((kind: ProjectWorkKind) => <label key={kind}>{kind}
      <select className="ui-input" value={ids[kind] ?? ''} onChange={e => setIds(old => {
        const next = { ...old }; if (e.target.value) next[kind] = e.target.value; else delete next[kind]; return next;
      })}>
        <option value="">{tr('Global default', 'Predefinito globale')}{settings?.projectTeamDefaults?.[kind] ?
          ' · ' + (presets.find(p => p.id === settings.projectTeamDefaults?.[kind])?.name ?? '?') : ''}</option>
        {ids[kind] && !presets.some(p => p.id === ids[kind] && p.kind === kind) &&
          <option value={ids[kind]}>{tr('Missing preset', 'Preset mancante')} · {ids[kind]}</option>}
        {presets.filter(p => p.kind === kind).map(p => <option key={p.id} value={p.id}>{p.name}</option>)}
      </select>
    </label>)}
    <Button variant="secondary" disabled={busy} onClick={() => {
      if (JSON.stringify(ids) !== JSON.stringify(stored?.value.presetIds ?? {}) &&
          !window.confirm(tr('Discard the unsaved selection?', 'Scartare la selezione non salvata?'))) return;
      setNotice(''); setRefresh(n => n + 1); onSaved();
    }}>{tr('Reload team selection', 'Ricarica squadra')}</Button>
    <Button disabled={!stored || busy || invalid} onClick={() => {
      if (!stored) return;
      setBusy(true); setError('');
      void request<Stored<ProjectTeamSelection>>('/projects/' + projectId + '/team', 'PUT', { revision: stored.revision, presetIds: ids })
        .then(t => { setStored(t); setIds(t.value.presetIds); onSaved(); })
        .catch(e => setError(String(e.message ?? e))).finally(() => setBusy(false));
    }}>{tr('Save project team', 'Salva squadra del progetto')}</Button>
  </details>;
}
