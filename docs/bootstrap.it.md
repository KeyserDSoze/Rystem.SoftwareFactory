# Installazione guidata

Dal [portale](https://keyserdsoze.github.io/Rystem.SoftwareFactory/install.html)
puoi scaricare lo script PowerShell per Windows o lo script shell per macOS e
Linux. Controlla il contenuto prima di eseguirlo. Gli script sono presenti anche
negli archivi della release.

## Windows

Da PowerShell, nella cartella dello script, esegui `.\install.ps1`.
Se necessario, lo script propone l’installazione di WSL e Docker Desktop tramite
Windows Package Manager. Windows può chiedere privilegi amministrativi e un
riavvio. Dopo il riavvio riesegui lo script. Docker Desktop può richiedere
l’accettazione delle condizioni nell’app. Servono Windows App Installer e la
virtualizzazione hardware.

## macOS e Linux

Dalla cartella dello script esegui `sh ./install.sh`. Su macOS lo script
scarica Docker Desktop dal sito ufficiale, verifica la firma dell’app e
richiede l’approvazione amministrativa per l’installazione.

Su Ubuntu, Debian e Fedora può installare Docker Engine e Compose dal
repository ufficiale. Lo script evita di rimuovere automaticamente pacchetti
in conflitto. Sulle altre distribuzioni installa Docker con Compose seguendo
le istruzioni della distribuzione. Su Linux, `--docker-group` può aggiungere
l’utente al gruppo Docker dopo conferma. Questo accesso equivale ai privilegi
di root. Esci dalla sessione e accedi di nuovo prima di riprovare. Puoi anche
configurare Docker in modalità rootless.

Esegui lo script come utente normale, senza sudo. Lo script richiede i
privilegi solo per le modifiche di sistema. Le licenze restano da accettare
nell’app del produttore.

## Opzioni

| Shell | PowerShell | Effetto |
| --- | --- | --- |
| `--prerequisites-only` | `-PrerequisitesOnly` | Prepara solo Docker e Compose |
| `--yes` | `-Yes` | Conferma le modifiche descritte dallo script |
| `--no-autostart` | `-NoAutostart` | Disabilita l’avvio al login |
| `--allow-pages` | `-AllowPages` | Consente il collegamento da GitHub Pages |
| `--docker-group` | — | Concede accesso al gruppo Docker su Linux |

Lo script scarica il client dalla release del progetto e confronta SHA-256
con SHA256SUMS. Il checksum verifica l’integrità. Una release senza firma
digitale non fornisce una prova dell’identità del produttore.

Il runtime .NET è incluso nel client. Docker costruisce API e interfaccia e
avvia PostgreSQL e il worker di verifica gestita. Xcode, Unreal, Blender,
Kubernetes, Cloudflare e le credenziali AI richiedono configurazione separata.
Consulta [la guida locale](local-client.it.md) e [i worker nativi](native-worker.md).
