const os = document.getElementById('os');
const arch = document.getElementById('arch');
const byId = id => document.getElementById(id);
let italian = false;
let release = null;
const copy = {
  en: {
    title: 'Install Software Factory locally', intro: 'Run the workspace, API, database and managed verification worker on your computer.',
    os: 'Operating system', arch: 'Architecture', steps: 'Installation', language: 'Italiano',
    instructions: ['Download the installer script for your system, or extract the client ZIP.', 'Review the script, then run the command below.',
      'Approve system changes when prompted and review Docker licensing in the vendor app.', 'After startup, use the installed client with the open command.'],
    note: 'The scripts install missing Docker prerequisites with your approval. The first startup downloads and builds container images. Review the script and verify the release checksum before installing.',
    privacy: 'The installer registers a per-user login startup. Add --allow-pages to permit this GitHub Pages origin to connect to the local API. The local workspace works without Pages.',
    all: 'All releases and checksums', download: 'Download', missing: 'Release unavailable. Use the releases link below.'
  },
  it: {
    title: 'Installa Software Factory sul PC', intro: 'Esegui area di lavoro, API, database e worker di verifica gestita sul tuo computer.',
    os: 'Sistema operativo', arch: 'Architettura', steps: 'Installazione', language: 'English',
    instructions: ['Scarica lo script per il sistema operativo oppure estrai lo ZIP del client.', 'Controlla lo script ed esegui il comando qui sotto.',
      'Approva le modifiche di sistema quando richiesto e verifica le condizioni Docker nell’app del produttore.', 'Dopo l’avvio usa il comando open del client installato.'],
    note: 'Gli script installano i prerequisiti Docker mancanti con il tuo consenso. Al primo avvio vengono scaricate e costruite le immagini. Controlla lo script e il checksum della release.',
    privacy: 'Il client viene avviato al login per questo utente. Aggiungi --allow-pages per consentire a GitHub Pages di collegarsi alla API locale. L’area locale funziona anche senza Pages.',
    all: 'Tutte le release e i checksum', download: 'Scarica', missing: 'Release non disponibile. Usa il collegamento alle release.'
  }
};
const platform = navigator.userAgentData?.platform || navigator.platform || navigator.userAgent;
os.value = /win/i.test(platform) ? 'win' : /mac/i.test(platform) ? 'osx' : 'linux';
if (/arm|aarch64/i.test(navigator.userAgent)) arch.value = 'arm64';
function render() {
  const t = copy[italian ? 'it' : 'en'];
  document.documentElement.lang = italian ? 'it' : 'en';
  for (const [id, value] of Object.entries({title:t.title, intro:t.intro, 'os-label':t.os, 'arch-label':t.arch,
      'steps-title':t.steps, language:t.language, note:t.note, privacy:t.privacy, all:t.all})) byId(id).textContent = value;
  byId('steps').replaceChildren(...t.instructions.map(s => {const li = document.createElement('li'); li.textContent = s; return li;}));
  byId('command').textContent = os.value === 'win' ? '.\\install.ps1' : 'sh ./install.sh';
  const name = 'software-factory-local-' + os.value + '-' + arch.value + '.zip';
  const asset = release?.assets?.find(a => a.name === name);
  byId('download').hidden = !asset;
  byId('download').style.display = asset ? 'inline-block' : 'none';
  if (asset) {
    byId('download').href = asset.browser_download_url;
    byId('download').textContent = t.download + ' ' + name;
    byId('release').textContent = release.tag_name;
  } else if (release !== null) byId('release').textContent = t.missing;
}
byId('language').addEventListener('click', () => { italian = !italian; render(); });
os.addEventListener('change', render);
arch.addEventListener('change', render);
render();
if (navigator.userAgentData?.getHighEntropyValues) {
  navigator.userAgentData.getHighEntropyValues(['architecture']).then(info => {
    if (info.architecture === 'arm' && !arch.dataset.changed) { arch.value = 'arm64'; render(); }
  }).catch(() => {});
}
arch.addEventListener('change', () => { arch.dataset.changed = 'true'; });
fetch('https://api.github.com/repos/KeyserDSoze/Rystem.SoftwareFactory/releases?per_page=30')
  .then(r => { if (!r.ok) throw new Error('Release lookup failed'); return r.json(); })
  .then(list => { release = list.find(r => !r.draft && r.tag_name.startsWith('factory-local-v')) || {}; render(); })
  .catch(() => { release = {}; render(); });
