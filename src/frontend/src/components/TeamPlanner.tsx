import { tasks, type Settings } from '../lib/api';
import { Button } from './ui/button';
import { Input } from './ui/input';

export function TeamPlanner({ value, onChange, italian }: {
  value: Settings; onChange: (value: Settings) => void; italian: boolean;
}) {
  const squads = value.squads ?? [];
  const update = (index: number, patch: Partial<typeof squads[number]>) =>
    onChange({ ...value, squads: squads.map((s, i) => i === index ? { ...s, ...patch } : s) });
  return <section className="team-planner"><h3>{italian ? 'Squadre per attività' : 'Task squads'}</h3>
    <p>{italian ? 'Ordina i ruoli e scegli quanti cicli eseguire. Senza gruppo si usano i ruoli inclusi nei gruppi predefiniti.' :
      'Order roles and choose the number of rounds. Activities without a group use roles marked for default groups.'}</p>
    {squads.map((s, i) => <div className="team-card" key={i}>
      <label>ID<Input value={s.id} onChange={e => update(i, { id: e.target.value })}/></label>
      <label>{italian ? 'Attività' : 'Task'}<select className="ui-input" value={s.task} onChange={e =>
        update(i, { task: e.target.value, roleIds: value.roles.filter(r => r.task === e.target.value).slice(0, 1).map(r => r.id) })}>
        {tasks.filter(t => t === s.task || !squads.some(x => x.task === t)).map(t => <option key={t}>{t}</option>)}</select></label>
      <label>{italian ? 'Ruoli in ordine, separati da virgole' : 'Ordered role IDs, comma separated'}
        <Input defaultValue={s.roleIds.join(', ')} key={s.task} onChange={e =>
          update(i, { roleIds: e.target.value.split(',').map(x => x.trim()).filter(Boolean) })}/></label>
      <label>{italian ? 'Cicli' : 'Rounds'}<select className="ui-input" value={s.rounds} onChange={e => update(i, { rounds: +e.target.value })}>
        {[1, 2, 3].map(n => <option key={n}>{n}</option>)}</select></label>
      <Button variant="ghost" size="sm" onClick={() => onChange({ ...value, squads: squads.filter((_, n) => n !== i) })}>
        {italian ? 'Rimuovi' : 'Remove'}</Button>
      <small>{italian ? 'Ruoli disponibili' : 'Available roles'} · {value.roles.filter(r => r.task === s.task).map(r => r.id).join(', ') || '—'}</small>
    </div>)}
    <Button variant="secondary" size="sm" disabled={squads.length >= tasks.length} onClick={() => {
      const task = tasks.find(t => !squads.some(s => s.task === t));
      if (task) onChange({ ...value, squads: [...squads, { id: 'squad-' + task, task,
        roleIds: value.roles.filter(r => r.task === task).slice(0, 1).map(r => r.id), rounds: 1 }] });
    }}>{italian ? 'Aggiungi squadra' : 'Add squad'}</Button>
  </section>;
}
