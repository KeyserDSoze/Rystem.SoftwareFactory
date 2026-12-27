const base = process.env.VITE_FACTORY_BASE || '/';
if (!/^\/(?:[A-Za-z0-9._-]+\/)*$/.test(base) || base.split('/').includes('..')) {
  throw new Error('Pages base must be an absolute path ending in a slash.');
}
const api = process.env.VITE_FACTORY_API_URL;
if (api) {
  const url = new URL(api);
  if (url.protocol !== 'https:' || url.username || url.password || url.search || url.hash) {
    throw new Error('The public API URL must use HTTPS and contain no credentials, query or fragment.');
  }
}
console.log('Pages configuration is valid. The API URL can also be supplied in the browser.');
