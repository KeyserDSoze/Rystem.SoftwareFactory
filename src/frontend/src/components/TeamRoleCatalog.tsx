import { useEffect, useState } from 'react';
import { request, type Settings } from '../lib/api';
import { Button } from './ui/button';

type Definition = { id: string; nameEn: string; nameIt: string; areaEn: string; areaIt: string; task: string; instructions: string };
export function TeamRoleCatalog({ value, onChange, italian, connected }: {
  value: Settings; onChange: (v: Settings) => void; italian: boolean; connected: boolean;
}) {
  const [roles, setRoles] = useState<Definition[]>([]);
  const [selected, setSelected] = useState('');
  const [error, setError] = useState('');
  useEffect(() => {
    if (!connected) return;
    let active = true;
    void request<Definition[]>('/team/roles/catalog').then(r => { if (active) setRoles(r); })
      .catch(e => { if (active) setError(String(e.message ?? e)); });
    return () => { active = false; };
  }, [connected]);
  const available = roles.filter(r => !value.roles.some(x => x.id === r.id));
  const add = () => {
    const role = available.find(r => r.id === selected);
    if (!role) return;
    onChange({ ...value, roles: [...value.roles, { id: role.id, instructions: role.instructions,
      task: role.task, includeInDefaultSquads: false }] });
    setSelected('');
  };
  return <section className="team-planner">
    <h3>{italian ? 'Catalogo dei ruoli software' : 'Software role catalog'}</h3>
    <p>{italian ? 'Aggiungi alla squadra i ruoli necessari. Assegnali ai gruppi di lavoro per utilizzarli.' :
      'Add the roles your team needs. Assign them to work groups to use them.'}</p>
    <select className="ui-input" aria-label={italian ? 'Ruolo dal catalogo' : 'Catalog role'} value={selected}
      onChange={e => setSelected(e.target.value)}>
      <option value="">{italian ? 'Seleziona un ruolo' : 'Select a role'}</option>
      {available.map(r => <option key={r.id} value={r.id}>{italian ? r.nameIt + ' · ' + r.areaIt : r.nameEn + ' · ' + r.areaEn}</option>)}
    </select>
    <Button type="button" variant="secondary" disabled={!selected || !available.some(r => r.id === selected)} onClick={add}>
      {italian ? 'Aggiungi ruolo' : 'Add role'}</Button>
    {error && <p role="alert">{error}</p>}
  </section>;
}
