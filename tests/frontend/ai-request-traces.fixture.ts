export const exampleTrace = {
  id: '4c918d20-85ba-4ff4-89cb-87e35ba690a8', task: 'analysis', mode: 'text',
  startedAt: '2026-01-01T10:00:00Z', finishedAt: '2026-01-01T10:00:01Z', status: 'succeeded',
  attempts: [
    { usageId: null, targetIndex: 0, attemptIndex: 0, integrationId: 'primary', model: 'model-a',
      provider: 'openai', status: 'http-429', sent: true, retryScheduled: true, durationMs: 120 },
    { usageId: null, targetIndex: 0, attemptIndex: 1, integrationId: 'primary', model: 'model-a',
      provider: 'openai', status: 'succeeded', sent: true, retryScheduled: false, durationMs: 410 }
  ]
};
