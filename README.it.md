# Rystem Software Factory

La Factory organizza progetti e suite software, propone funzionalità con l’AI e genera struttura, test e codice. Le approvazioni e le verifiche rosso e verde sono registrate per revisione.

Per avviare l’ambiente locale installa Docker Compose e Python 3, poi esegui `./scripts/start.sh`. Apri http://127.0.0.1:5173 e inserisci nelle impostazioni il token amministratore generato in .env. Configura i modelli AI e le relative credenziali sul server.

La verifica dei progetti richiede l’esecutore descritto in [operations](docs/operations.md). Il worker Linux supporta .NET e React. Per iOS, Android, Unreal e Blender configura il [worker nativo](docs/native-worker.md) su un Mac Apple Silicon dedicato con le immagini VM e gli SDK necessari.

Le guide illustrate sono disponibili in [inglese](guides/dist/workspace.en.pdf) e [italiano](guides/dist/workspace.it.pdf).

## Copilot, squadre e pubblicazione

Il Copilot usa strumenti contestuali e propone modifiche da approvare. Le squadre AI hanno ruoli, modelli e cicli configurabili. L’autopilot mostra il piano e i checkpoint e può fermarsi alle approvazioni.

Le istruzioni per pubblicare la UI su GitHub Pages sono in [GitHub Pages](docs/pages.md). API e worker devono essere ospitati separatamente. Per i dettagli operativi consulta [Copilot e squadre](docs/copilot.md).

## Squadra di progetto e versioni

Analisti, sviluppatori, revisori e specialisti contribuiscono al progetto.
Il capo progetto decide se proseguire. Puoi configurare ruoli e modelli,
confrontare e ripristinare revisioni, cercare file e consultare l’utilizzo AI.
Consulta [Squadra di progetto](docs/project-work.md) e [Utilizzo AI](docs/ai-usage.md).

## Installazione locale

Installa il client per Windows, macOS o Linux dal [portale di download](https://keyserdsoze.github.io/Rystem.SoftwareFactory/install.html). Consulta [Software Factory Local](docs/local-client.it.md) per avvio, sicurezza e aggiornamenti.

Gli [script guidati](docs/bootstrap.it.md) possono installare Docker e Compose sui sistemi supportati.

## Verifica remota e GitHub

Registra i PC in Impostazioni e consulta risultati e copertura dei flussi in
Qualità. La [guida alla verifica remota](docs/remote-verification.it.md)
spiega trasferimento HTTPS, installazione e isolamento. Il
[flusso GitHub](docs/repository-workflow.md) comprende importazione, pull
request, MCP e CLI.
