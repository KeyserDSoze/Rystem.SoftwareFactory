import { useCallback, useEffect, useState } from 'react';
import { request } from '../lib/api';
import { Button } from './ui/button';

type Connection = { provider: string; configured: boolean; connected: boolean; expiresAt: string | null };
type Authorization = { url: string; expiresAt: string };
const labels: Record<string, string> = { github: 'GitHub', google: 'Google Drive', onedrive: 'OneDrive' };

export function OAuthConnections({ connected, italian }: { connected: boolean; italian: boolean }) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [items, setItems] = useState<Connection[]>([]);
  const [links, setLinks] = useState<Record<string, Authorization>>({});
  const [error, setError] = useState('');
  const [busy, setBusy] = useState('');
  const reload = useCallback(async () => {
    const data = await request<Connection[]>('/oauth');
    setItems(Array.isArray(data) ? data : []);
  }, []);
  useEffect(() => {
    if (!connected) { setItems([]); setLinks({}); return; }
    void reload().catch(e => setError(String(e)));
  }, [connected, reload]);
  async function begin(provider: string) {
    setBusy(provider); setError('');
    try {
      const result = await request<Authorization>('/oauth/' + provider + '/begin', 'POST');
      const url = new URL(result.url);
      const hosts: Record<string, string> = { github: 'github.com', google: 'accounts.google.com', onedrive: 'login.microsoftonline.com' };
      if (url.protocol !== 'https:' || url.hostname !== hosts[provider]) throw new Error('Invalid authorization URL.');
      setLinks(old => ({ ...old, [provider]: result }));
    } catch (e) { setError(String(e)); } finally { setBusy(''); }
  }
  async function disconnect(provider: string) {
    if (!window.confirm(tr('Remove the stored OAuth connection? Existing server tokens may still be used.',
      'Rimuovere la connessione OAuth? Gli eventuali token server restano utilizzabili.'))) return;
    setBusy(provider); setError('');
    try {
      await request('/oauth/' + provider + '/disconnect', 'POST');
      setLinks(old => { const next = { ...old }; delete next[provider]; return next; });
      await reload();
    } catch (e) { setError(String(e)); } finally { setBusy(''); }
  }
  return <section className="panel ui-card"><div className="section-heading">
    <h2>{tr('OAuth connections', 'Connessioni OAuth')}</h2>
    <Button variant="secondary" disabled={!connected || !!busy} onClick={() => void reload().catch(e => setError(String(e)))}>
      {tr('Refresh status', 'Aggiorna stato')}</Button></div>
    <p>{tr('Configure OAuth clients on the API server. Authorize in a separate tab, then refresh the status.',
      'Configura i client OAuth sul server API. Autorizza in una nuova scheda, poi aggiorna lo stato.')}</p>
    {items.map(item => <div className="job" key={item.provider}><strong>{labels[item.provider] ?? item.provider}</strong> ·
      {' '}{!item.configured ? tr('Not configured', 'Non configurato') : item.connected ? tr('Connected', 'Connesso') : tr('Disconnected', 'Non connesso')}
      {item.expiresAt && <p>{tr('Access token expiry', 'Scadenza token di accesso')} · {new Date(item.expiresAt).toLocaleString()}</p>}
      <div className="action-row"><Button variant="secondary" disabled={!connected || !item.configured || !!busy}
        onClick={() => void begin(item.provider)}>{tr('Authorize', 'Autorizza')}</Button>
        {item.connected && <Button variant="ghost" disabled={!!busy} onClick={() => void disconnect(item.provider)}>{tr('Disconnect', 'Disconnetti')}</Button>}
        {links[item.provider] && <a href={links[item.provider].url} target="_blank" rel="noopener noreferrer">
          {tr('Open authorization page', 'Apri pagina di autorizzazione')}</a>}</div>
    </div>)}
    {error && <p role="alert">{error}</p>}
  </section>;
}
