import { useState } from 'react';
import { type Project, type ProjectWorkKind } from '../lib/api';
import { Button } from './ui/button';
import { Input, Textarea } from './ui/input';

export type ArtifactKind = Extract<ProjectWorkKind, 'scaffold' | 'tests' | 'code'>;
export const isArtifactKind = (kind: ProjectWorkKind): kind is ArtifactKind => kind === 'scaffold' || kind === 'tests' || kind === 'code';
export type ArtifactMode = 'evaluate' | 'complete' | 'refine' | 'rewrite';
export const artifactKindAt = (stage: Project['stage']): ArtifactKind | null =>
  stage === 'ScriptReady' ? 'scaffold' : stage === 'TestsReady' ? 'tests' : stage === 'CodeReady' ? 'code' : null;
export const matchesArtifact = (kind: ArtifactKind, path: string) => {
  const name = path.split('/').at(-1)?.toLowerCase() ?? '';
  if (path.split('/').some(p => p.toLowerCase() === '.git') ||
    (name.startsWith('.env') && name !== '.env.example') ||
    ['id_rsa', 'id_ed25519', 'credentials.json'].includes(name) || /\.(pem|key|pfx|p12)$/.test(name)) return false;
  const src = path.startsWith('src/'), test = path.startsWith('tests/');
  const projectFile = src && (path.endsWith('.csproj') || path.endsWith('/package.json') || path.endsWith('.slnx'));
  return kind === 'scaffold' ? !test && (!src || projectFile) : kind === 'tests' ? test : src && !projectFile;
};

export function ArtifactPicker({ project, kind, paths, onChange, italian, allowed, disabled }: {
  project: Project; kind: ArtifactKind; paths: string[]; onChange: (paths: string[]) => void;
  italian: boolean; allowed?: string[] | null; disabled?: boolean;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [query, setQuery] = useState('');
  const matching = project.artifacts.filter(a => matchesArtifact(kind, a.path) && (!allowed || allowed.includes(a.path)) &&
    a.path.toLowerCase().includes(query.toLowerCase())).map(a => a.path).sort();
  return <div className="artifact-picker">
    <label>{tr('Filter files', 'Filtra file')}<Input value={query} onChange={e => setQuery(e.target.value)}/></label>
    <p>{tr('Selected files', 'File selezionati')} · {paths.length}/12</p>
    {matching.slice(0, 100).map(path => <label className="check-label" key={path}>
      <input type="checkbox" checked={paths.includes(path)}
        disabled={disabled || (!paths.includes(path) && paths.length >= 12)}
        onChange={e => onChange(e.target.checked ? [...paths, path] : paths.filter(p => p !== path))}/>
      <span>{path}</span>
    </label>)}
    {matching.length > 100 && <p>{tr('Filter to see more files.', 'Filtra per vedere altri file.')}</p>}
    {!matching.length && <p>{tr('No matching files.', 'Nessun file corrispondente.')}</p>}
    {!!paths.length && <Button variant="ghost" size="sm" disabled={disabled} onClick={() => onChange([])}>
      {tr('Clear selection', 'Azzera selezione')}</Button>}
  </div>;
}

export function ArtifactWorkForm({ project, kind, italian, disabled, onStart }: {
  project: Project; kind: ArtifactKind; italian: boolean; disabled: boolean;
  onStart: (mode: ArtifactMode, paths: string[], objective?: string) => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [mode, setMode] = useState<ArtifactMode>('evaluate');
  const [paths, setPaths] = useState<string[]>([]);
  const [objective, setObjective] = useState('');
  const needsObjective = mode === 'refine' || mode === 'rewrite';
  return <details>
    <summary>{tr('Work on selected files', 'Lavora sui file selezionati')}</summary>
    <p>{tr('Select saved files for this deliverable. Changes require review and explicit application.',
      'Seleziona file salvati per questo risultato. Le modifiche richiedono revisione e applicazione esplicita.')}</p>
    <label>{tr('Work mode', 'Modalità di lavoro')}
      <select className="ui-input" value={mode} onChange={e => setMode(e.target.value as ArtifactMode)}>
        <option value="evaluate">{tr('Evaluate', 'Valuta')}</option>
        <option value="complete">{tr('Complete by appending', 'Completa aggiungendo in coda')}</option>
        <option value="refine">{tr('Refine', 'Rifinisci')}</option>
        <option value="rewrite">{tr('Rewrite', 'Riscrivi')}</option>
      </select>
    </label>
    <ArtifactPicker key={kind} project={project} kind={kind} paths={paths} onChange={setPaths} italian={italian} disabled={disabled}/>
    {needsObjective && <label>{tr('File revision objective', 'Obiettivo revisione file')}
      <Textarea maxLength={4000} value={objective} onChange={e => setObjective(e.target.value)}/>
    </label>}
    <Button variant="secondary" disabled={disabled || !paths.length || (needsObjective && !objective.trim())}
      onClick={() => onStart(mode, paths, needsObjective ? objective.trim() : undefined)}>
      {tr('Start selected-file session', 'Avvia sessione sui file selezionati')}</Button>
  </details>;
}
