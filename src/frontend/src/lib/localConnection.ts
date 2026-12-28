// The local launcher passes the token in a fragment, which is never sent to the web server.
// Only the loopback workspace may consume this handoff.
export function consumeLocalConnection() {
  if (window.location.protocol !== 'http:' || window.location.hostname !== '127.0.0.1') return;
  const fragment = new URLSearchParams(window.location.hash.slice(1));
  const token = fragment.get('factory-connect');
  if (token === null) return;
  window.history.replaceState(null, '', window.location.pathname + window.location.search);
  if (!/^[a-f0-9]{64}$/.test(token)) return;
  sessionStorage.setItem('factory-api-base', '');
  sessionStorage.setItem('factory-token-base', '');
  sessionStorage.setItem('factory-token', token);
}
