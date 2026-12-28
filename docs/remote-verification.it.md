# Verifica su PC remoto

Il PC interroga l'API con richieste HTTPS in uscita. Non serve aprire porte
in ingresso sul PC. Da Impostazioni registra il PC e copia il token mostrato
una sola volta. Seleziona le piattaforme effettivamente installate.

Il PC richiede un lavoro, scarica lo ZIP della revisione con il suo hash
SHA-256, controlla il digest e avvia i test in Docker senza accesso alla rete.
Per le piattaforme native sono disponibili VM Tart con SSH verificato.
Il risultato torna all'API con il lease e l'hash del pacchetto. In Qualità
si vedono riepilogo, singoli test e collegamenti ai flussi. Il marcatore
`[flow:ID-FLUSSO]` nel nome del test permette di associare il risultato
al flusso. I flussi senza test associati sono segnalati.

## Installazione

Scarica lo ZIP della release adatto alla macchina, controlla SHA256SUMS e
installa Docker con Compose. Estrai lo ZIP. Per preparare Docker puoi usare
`install.ps1 -PrerequisitesOnly` su Windows o
`./install.sh --prerequisites-only` su macOS e Linux. In PowerShell imposta
`FACTORY_WORKER_URL` e `FACTORY_WORKER_TOKEN` nell'ambiente del processo,
poi esegui `client\Factory.Local.exe worker-install`. Su Linux e macOS usa
le stesse variabili e `./client/Factory.Local worker-install`. Evita di
scrivere il token nella cronologia del terminale. La guida inglese contiene
gli esempi completi.

Il client salva il token nella directory dati dell'utente e registra l'avvio
al login. Per un'esecuzione temporanea usa `worker`. Per rimuovere avvio e
credenziale usa `worker-uninstall`, poi revoca il PC nell'app. I test
generati restano isolati e le dipendenze devono essere presenti nell'immagine
di verifica. Per i requisiti nativi consulta [la guida](native-worker.md).

Usa HTTPS anche tramite Cloudflare Tunnel. HTTP remoto richiede
`--allow-insecure-http` e rende visibili token e codice sulla rete.
Il controllo SHA-256 verifica l'integrità del trasferimento, mentre il PC
resta un componente fidato per l'esecuzione e il resoconto. Usa macchine
dedicate per codice non fidato. GitHub Pages ospita soltanto l'interfaccia.
