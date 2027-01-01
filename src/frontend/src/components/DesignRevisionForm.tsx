import { useState } from 'react';
import { Button } from './ui/button';
import { Textarea } from './ui/input';

export function DesignRevisionForm({ italian, disabled, onStart }: {
  italian: boolean; disabled: boolean; onStart: (mode: 'refine' | 'rewrite', objective: string) => void;
}) {
  const tr = (en: string, it: string) => italian ? it : en;
  const [mode, setMode] = useState<'refine' | 'rewrite'>('refine');
  const [objective, setObjective] = useState('');
  return <details>
    <summary>{tr('Refine or rewrite design', 'Rifinisci o riscrivi il disegno')}</summary>
    <p>{tr('Choose how to revise the saved design and describe the goal. The selected feature scope applies.',
      'Scegli come rivedere il disegno e descrivi l’obiettivo. Si applica l’ambito selezionato.')}</p>
    <label>{tr('Revision mode', 'Modalità di revisione')}
      <select className="ui-input" value={mode} onChange={e => setMode(e.target.value as 'refine' | 'rewrite')}>
        <option value="refine">{tr('Refine', 'Rifinisci')}</option>
        <option value="rewrite">{tr('Rewrite', 'Riscrivi')}</option>
      </select>
    </label>
    <p>{mode === 'refine'
      ? tr('Make small changes while preserving feature structure.', 'Apporta modifiche limitate mantenendo la struttura.')
      : tr('Reorganize or add features while retaining existing IDs.', 'Riorganizza o aggiungi funzionalità mantenendo gli ID esistenti.')}</p>
    <label>{tr('Revision objective', 'Obiettivo della revisione')}
      <Textarea value={objective} maxLength={4000} onChange={e => setObjective(e.target.value)}/>
    </label>
    <Button variant="secondary" disabled={disabled || !objective.trim()} onClick={() => onStart(mode, objective.trim())}>
      {tr('Start design revision', 'Avvia revisione del disegno')}
    </Button>
  </details>;
}
