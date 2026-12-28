import { useCallback, useEffect, useState } from 'react';
import { request, type Job, type Worker } from '../lib/api';
import { Button } from './ui/button';
import { Card } from './ui/card';
import { Input } from './ui/input';

export function WorkerManager({ italian }: { italian: boolean }) {
  const [workers, setWorkers] = useState<Worker[]>([]);
  const [name, setName] = useState('');
  const [capabilities, setCapabilities] = useState(['dotnet', 'react']);
  const [token, setToken] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const refresh = useCallback(async () => setWorkers(await request<Worker[]>('/workers')), []);
  useEffect(() => { void refresh().catch(e => setError(String(e))); }, [refresh]);
  async function perform(action: () => Promise<void>) {
    setBusy(true); setError('');
    try { await action(); } catch (e) { setError(e instanceof Error ? e.message : String(e)); }
    finally { setBusy(false); }
  }
  return <Card className="panel"><h2>{italian ? 'PC di verifica' : 'Verification PCs'}</h2>
    <p>{italian ? 'Registra un PC per ricevere pacchetti e restituire risultati tramite HTTPS.' : 'Register a PC to receive packages and return results over HTTPS.'}</p>
    {error && <p role="alert">{error}</p>}
    <form onSubmit={e => { e.preventDefault(); void perform(async () => {
      const issued = await request<{ worker: Worker; token: string }>('/workers', 'POST', { name, capabilities });
      setToken(issued.token); setName(''); await refresh();
    }); }}>
      <label>{italian ? 'Nome del PC' : 'PC name'}<Input required maxLength={120} value={name} onChange={e => setName(e.target.value)}/></label>
      <fieldset><legend>{italian ? 'Piattaforme installate' : 'Installed platforms'}</legend>
        {['dotnet', 'react', 'ios', 'android', 'unreal', 'blender'].map(p => <label key={p}>
          <input type="checkbox" checked={capabilities.includes(p)} onChange={e => setCapabilities(old => e.target.checked ? [...old, p] : old.filter(x => x !== p))}/> {p}
        </label>)}
      </fieldset>
      <Button disabled={busy || !name.trim() || !capabilities.length}>{italian ? 'Registra PC' : 'Register PC'}</Button>
    </form>
    {token && <div role="status"><p>{italian ? 'Copia il token ora. Non sarà mostrato di nuovo.' : 'Copy the token now. It will not be shown again.'}</p>
      <Input readOnly value={token} aria-label="Worker token" onFocus={e => e.target.select()}/>
      <Button variant="ghost" onClick={() => setToken('')}>{italian ? 'Nascondi' : 'Hide'}</Button></div>}
    {workers.map(w => <div className="job" key={w.id}><strong>{w.name}</strong> · {w.capabilities.join(', ')} · {w.enabled ? 'active' : 'revoked'}
      {w.enabled && <Button variant="ghost" disabled={busy} onClick={() => {
        if (window.confirm(italian ? 'Revocare questo PC?' : 'Revoke this PC?')) void perform(async () => {
          await request('/workers/' + w.id + '/revoke', 'POST'); setToken(''); await refresh();
        });
      }}>{italian ? 'Revoca' : 'Revoke'}</Button>}</div>)}
    <a href="https://github.com/KeyserDSoze/Rystem.SoftwareFactory/blob/main/docs/remote-verification.md" target="_blank" rel="noreferrer">
      {italian ? 'Guida alla configurazione del PC' : 'PC setup guide'}</a>
  </Card>;
}

export function JobEvidence({ job, italian }: { job: Job; italian: boolean }) {
  return <div className="job"><span className="pill">{job.phase} · {job.status}</span>
    {job.workerId && <p>PC · {job.workerId}</p>}
    {job.summary && <pre>{job.summary}</pre>}
    {job.report && <details><summary>{italian ? 'Risultati dei singoli test' : 'Individual test results'} ({job.report.checks.length})</summary>
      <p>SHA-256 · {job.report.archiveSha256}</p>
      {job.report.flowCoverage?.length ? <><h3>{italian ? 'Copertura dei flussi' : 'Flow coverage'}</h3>
        <ul>{job.report.flowCoverage.map(f => <li key={f.flowId}>{f.flowId} · {f.checks.length ? f.checks.join(', ') : italian ? 'Nessun test associato' : 'No mapped test'}</li>)}</ul></> : null}
      <ul>{job.report.checks.map((c, i) => <li key={i}>{c.platform} · {c.status} · {c.name}</li>)}</ul>
    </details>}
  </div>;
}
