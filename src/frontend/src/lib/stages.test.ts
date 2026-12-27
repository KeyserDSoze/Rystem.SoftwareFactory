import { describe, expect, it } from 'vitest';
import { actionsFor } from './stages';

describe('workflow actions', () => {
  it('requires explicit approval and verification', () => {
    expect(actionsFor('DesignReady')).toEqual(['approve-design']);
    expect(actionsFor('ScriptReady')).toEqual(['approve-script']);
    expect(actionsFor('TestsReady')).toEqual(['verify']);
    expect(actionsFor('CodeReady')).toEqual(['verify']);
    expect(actionsFor('Reviewed')).toEqual([]);
  });
});
