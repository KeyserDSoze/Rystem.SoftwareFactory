import { useEffect, useRef, useState } from 'react';
import { Button } from './ui/button';

type SpeechResult = { isFinal: boolean; 0: { transcript: string } };
type SpeechEvent = { resultIndex: number; results: ArrayLike<SpeechResult> };
type Recognition = {
  lang: string; continuous: boolean; interimResults: boolean;
  onresult: ((event: SpeechEvent) => void) | null;
  onerror: ((event: { error: string }) => void) | null;
  onend: (() => void) | null;
  start: () => void; stop: () => void; abort: () => void;
};
type SpeechWindow = Window & {
  SpeechRecognition?: new () => Recognition;
  webkitSpeechRecognition?: new () => Recognition;
};

export function CopilotVoice({ italian, disabled, onTranscript, reply }: {
  italian: boolean; disabled: boolean; onTranscript: (text: string) => void; reply: string;
}) {
  const recognition = useRef<Recognition | null>(null);
  const [listening, setListening] = useState(false);
  const [error, setError] = useState('');
  const [consented, setConsented] = useState(false);
  const tr = (en: string, it: string) => italian ? it : en;
  const Speech = (window as SpeechWindow).SpeechRecognition ?? (window as SpeechWindow).webkitSpeechRecognition;
  useEffect(() => () => {
    if (recognition.current) { recognition.current.onend = null; recognition.current.abort(); }
    window.speechSynthesis?.cancel();
  }, []);
  useEffect(() => {
    if (disabled && recognition.current) recognition.current.stop();
  }, [disabled]);
  function toggle() {
    if (recognition.current) { recognition.current.stop(); return; }
    if (!Speech) return;
    if (!consented && !window.confirm(tr('Your browser may send microphone audio to its speech service. Enable dictation?',
      'Il browser potrebbe inviare l’audio al proprio servizio vocale. Attivare la dettatura?'))) return;
    setConsented(true); setError('');
    const r = new Speech();
    r.lang = italian ? 'it-IT' : 'en-US'; r.continuous = true; r.interimResults = false;
    r.onresult = event => {
      for (let i = event.resultIndex; i < event.results.length; i++) {
        const result = event.results[i];
        if (result.isFinal && result[0]?.transcript) onTranscript(result[0].transcript.trim());
      }
    };
    r.onerror = event => { setError(tr('Speech recognition failed: ', 'Riconoscimento vocale non riuscito: ') + event.error); };
    r.onend = () => { recognition.current = null; setListening(false); };
    recognition.current = r;
    try { r.start(); setListening(true); } catch { recognition.current = null; setListening(false); setError(tr('Microphone unavailable.', 'Microfono non disponibile.')); }
  }
  return <div className="action-row">
    {Speech && <Button type="button" variant="secondary" size="sm" disabled={disabled && !listening} onClick={toggle}>
      {listening ? tr('Stop dictation', 'Ferma dettatura') : tr('Dictate', 'Detta')}</Button>}
    {reply && 'speechSynthesis' in window && <Button type="button" variant="secondary" size="sm" onClick={() => {
      window.speechSynthesis.cancel();
      const utterance = new SpeechSynthesisUtterance(reply); utterance.lang = italian ? 'it-IT' : 'en-US';
      window.speechSynthesis.speak(utterance);
    }}>{tr('Read reply aloud', 'Leggi risposta')}</Button>}
    {listening && <span role="status">{tr('Listening…', 'In ascolto…')}</span>}
    {error && <span role="alert">{error}</span>}
  </div>;
}
