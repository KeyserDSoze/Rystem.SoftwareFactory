import { useState } from 'react';
import { request, type Project } from '../lib/api';
import { Button } from './ui/button';

const platforms = ['dotnet', 'react', 'ios', 'android', 'unreal', 'blender'];
export function ProjectPlatforms({ project, revision, italian, blocked, onChanged }: {
  project: Project; revision: number; italian: boolean; blocked: boolean; onChanged: () => void;
}) {
  const [selected, setSelected] = useState(project.platforms);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const tr = (en: string, it: string) => italian ? it : en;
  const changed = selected.length !== project.platforms.length || selected.some(p => !project.platforms.includes(p));
  return <details className="team-card"><summary>{tr('Project platforms', 'Piattaforme del progetto')}</summary>
    <p>{tr('Changes require new design approval before scaffolding.', 'Le modifiche richiedono una nuova approvazione del disegno prima della struttura.')}</p>
    <div className="checks">{platforms.map(p => <label key={p}><input type="checkbox" checked={selected.includes(p)}
      onChange={e => setSelected(old => e.target.checked ? [...old, p] : old.filter(x => x !== p))}/>{p}</label>)}</div>
    {error && <p role="alert">{error}</p>}
    <Button disabled={busy || blocked || !changed || !selected.length} onClick={() => {
      setBusy(true); setError('');
      void request('/projects/' + project.id + '/platforms', 'PUT', { revision, platforms: selected })
        .then(onChanged).catch(e => setError(String(e.message ?? e))).finally(() => setBusy(false));
    }}>{tr('Save platforms', 'Salva piattaforme')}</Button>
  </details>;
}
