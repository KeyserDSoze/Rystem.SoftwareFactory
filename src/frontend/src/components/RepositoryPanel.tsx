import { useState } from 'react';
import { request, type Project, type Stored, type Suite } from '../lib/api';
import { Button } from './ui/button';
import { Card } from './ui/card';
import { Input, Textarea } from './ui/input';

export function RepositoryImport({ italian, suites, onImported }: {
  italian: boolean; suites: Stored<Suite>[]; onImported: (p: Stored<Project>) => void
}) {
  const [repo, setRepo] = useState('');
  const [branch, setBranch] = useState('main');
  const [name, setName] = useState('');
  const [brief, setBrief] = useState('');
  const [suiteId, setSuiteId] = useState('');
  const [platforms, setPlatforms] = useState(['dotnet', 'react']);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  return <Card className="panel"><details><summary>{italian ? 'Importa da GitHub' : 'Import from GitHub'}</summary>
    <p>{italian ? 'Importa i file di testo da un ramo. I file binari e sensibili vengono esclusi.' : 'Import text files from a branch. Binary and sensitive files are excluded.'}</p>
    <form onSubmit={async e => {
      e.preventDefault(); setBusy(true); setError('');
      try {
        const p = await request<Stored<Project>>('/repositories/import', 'POST',
          { repository: repo, branch, name, brief, suiteId: suiteId || null, platforms });
        onImported(p);
      } catch (e) { setError(e instanceof Error ? e.message : String(e)); }
      finally { setBusy(false); }
    }}>
      <label>GitHub owner/repository<Input required value={repo} onChange={e => setRepo(e.target.value)} placeholder="owner/repository"/></label>
      <label>Branch<Input required value={branch} onChange={e => setBranch(e.target.value)}/></label>
      <label>{italian ? 'Nome' : 'Name'}<Input required value={name} onChange={e => setName(e.target.value)}/></label>
      <label>{italian ? 'Obiettivo' : 'Brief'}<Textarea required value={brief} onChange={e => setBrief(e.target.value)}/></label>
      <label>{italian ? 'Suite' : 'Suite'}<select className="ui-input" value={suiteId} onChange={e => setSuiteId(e.target.value)}>
        <option value="">—</option>{suites.map(s => <option key={s.value.id} value={s.value.id}>{s.value.name}</option>)}</select></label>
      <fieldset><legend>{italian ? 'Piattaforme' : 'Platforms'}</legend>{['dotnet', 'react', 'ios', 'android', 'unreal', 'blender'].map(p =>
        <label key={p}><input type="checkbox" checked={platforms.includes(p)} onChange={e => setPlatforms(old => e.target.checked ? [...old, p] : old.filter(x => x !== p))}/> {p}</label>)}</fieldset>
      <Button disabled={busy || !platforms.length}>{italian ? 'Importa progetto' : 'Import project'}</Button>
      {error && <p role="alert">{error}</p>}
    </form></details></Card>;
}

export function RepositoryPublish({ project, revision, italian }: { project: Project; revision: number; italian: boolean }) {
  const [branch, setBranch] = useState('factory/change');
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [url, setUrl] = useState('');
  if (!project.repository) return null;
  const source = project.repository;
  return <Card className="panel"><h2>GitHub</h2><p>{source.repository} · {source.branch} · {source.commit}</p>
    {source.skipped.length > 0 && <details><summary>{italian ? 'File esclusi' : 'Excluded files'} ({source.skipped.length})</summary>
      <ul>{source.skipped.map((p, i) => <li key={i}>{p}</li>)}</ul></details>}
    {project.stage === 'Reviewed' && <form onSubmit={async e => {
      e.preventDefault();
      if (!window.confirm(italian ? 'Pubblicare un nuovo ramo e aprire una pull request?' : 'Publish a new branch and open a pull request?')) return;
      setBusy(true); setMessage(''); setUrl('');
      try {
        const result = await request<{ branch: string; commit: string; pullRequestUrl: string | null }>(
          '/projects/' + project.id + '/repository/publish', 'POST', { revision, branch, pullRequest: true });
        setMessage(result.branch + ' · ' + result.commit); setUrl(result.pullRequestUrl ?? '');
      } catch (e) { setMessage(e instanceof Error ? e.message : String(e)); }
      finally { setBusy(false); }
    }}>
      <label>{italian ? 'Nuovo ramo' : 'New branch'}<Input required value={branch} onChange={e => setBranch(e.target.value)}/></label>
      <Button disabled={busy || !branch}>{italian ? 'Pubblica pull request' : 'Publish pull request'}</Button>
    </form>}
    {message && <p role="status">{message}</p>}
    {url && <a href={url} target="_blank" rel="noreferrer">Pull request →</a>}
  </Card>;
}
