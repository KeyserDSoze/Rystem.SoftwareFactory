export type Stage = 'Draft' | 'DesignReady' | 'DesignApproved' | 'ScriptReady' | 'ScriptApproved' | 'TestsReady' | 'RedVerified' | 'CodeReady' | 'GreenVerified' | 'Reviewed';
export type Action = 'run' | 'approve-design' | 'approve-script' | 'verify';
export function actionsFor(stage: Stage): Action[] {
  switch (stage) {
    case 'Draft': case 'DesignApproved': case 'ScriptApproved': case 'RedVerified': case 'GreenVerified': return ['run'];
    case 'DesignReady': return ['approve-design'];
    case 'ScriptReady': return ['approve-script'];
    case 'TestsReady': case 'CodeReady': return ['verify'];
    default: return [];
  }
}
