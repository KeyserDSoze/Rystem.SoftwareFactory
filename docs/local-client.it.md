# Software Factory Local

Il client installa un supervisore per utente che avvia lo stack Docker Compose
su loopback e gestisce le verifiche .NET e React in container isolati.
Per iOS, Android, Unreal e Blender serve un worker nativo configurato come
indicato in [native-worker.md](native-worker.md).

[Gli script di installazione](bootstrap.it.md) possono preparare Docker e Compose.

## Installazione

1. Installa e avvia Docker con Compose. Verifica `docker info` e
   `docker compose version`. Su Windows e macOS servono container Linux.
2. Apri il [portale](https://keyserdsoze.github.io/Rystem.SoftwareFactory/install.html),
   scegli sistema e architettura, scarica il file ZIP e verifica SHA256SUMS.
3. Estrai l’archivio. Su Linux e macOS esegui `./install.sh`. Su Windows
   esegui `.\client\Factory.Local.exe install` da PowerShell nella cartella
   estratta. Aggiungi `--allow-pages` per autorizzare il collegamento da Pages.
4. Il primo avvio costruisce le immagini. Usa `status` sul client installato
   per vedere URL e log, poi `open` per aprire il workspace con la sessione
   locale. Il token passa nel frammento dell’URL, rimosso subito dalla pagina.

## Gestione

| Comando | Comportamento |
| --- | --- |
| `start` | Avvia il supervisore |
| `stop` | Ferma supervisore e servizi mantenendo il database |
| `status` | Mostra stato, URL e percorso dei log |
| `open` | Apre il workspace locale |
| `config` | Mostra il percorso del file privato di configurazione |
| `uninstall` | Rimuove l’avvio al login e ferma i servizi, conservando dati e file |

Il client si trova in `releases/<versione>/client` nella cartella dati
dell’utente. Su Windows usa Local AppData/SoftwareFactory, su macOS
~/Library/Application Support/SoftwareFactory e su Linux
`$XDG_DATA_HOME/software-factory` o `~/.local/share/software-factory`.
Puoi modificare le porte nel file indicato da `config` e riavviare.

L’avvio usa il registro dell’utente su Windows, LaunchAgent su macOS e un
servizio systemd utente su Linux, con ripiego sull’autostart desktop. Docker
deve essere disponibile. Per aggiornare installa un nuovo archivio verificato.
Gli archivi sono ancora privi di firma digitale. Il checksum verifica
l’integrità e non certifica l’identità del produttore. Prima di tornare a una
versione precedente verifica la compatibilità del database e fai un backup.

Pages richiede l’opzione `--allow-pages` e può chiedere al browser il permesso
di accedere alla rete locale. Inserisci l’URL API loopback e il token
amministratore nelle impostazioni di connessione. Non condividere il file
di configurazione o l’URL di apertura con token. Cloudflare resta opzionale.
Consulta [la guida operativa](local-client.md) per sicurezza, dati e rimozione.
