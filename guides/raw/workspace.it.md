# Software Factory — Guida all’area di lavoro

## Aprire l’area di lavoro

La pagina Progetti mostra i progetti e le fasi dell’autopilot. Seleziona **Nuovo progetto** per inserire nome, descrizione, piattaforme ed eventuale suite.

![Area progetti](../images/projects-it.png)

## Collegare e configurare l’AI

Apri Impostazioni e inserisci il token amministratore fornito dall’operatore. Aggiungi un’integrazione con endpoint, modello e ID del segreto. Inserisci gli ID delle integrazioni in ordine di priorità per ogni task. Un ruolo può usare un percorso AI dedicato.

![Impostazioni e routing AI](../images/settings-it.png)

## Progettare e sviluppare

Apri un progetto e avvia l’autopilot. Controlla funzionalità, criteri di accettazione e flussi di test. Modifica il disegno se necessario, poi approvalo. Controlla e approva la struttura prima di generare i test.

Accoda la verifica nelle fasi rosso e verde. Aggiorna il progetto per vedere il risultato dell’esecutore. Puoi correggere e ripetere una verifica fallita. Scarica l’archivio per esaminare file ed evidenze.

## Copilot e squadre

Apri Copilot dalla barra superiore per chiedere informazioni sulla pagina o sul progetto selezionato. Controlla le proposte e scegli se applicarle, rifiutarle o annullarle. In Squadre AI configura ruoli, priorità dei modelli e squadre per attività. Il progetto mostra il piano e i checkpoint completati.

L’autopilot può fermarsi per approvare disegno e struttura. Imposta i limiti delle chiamate AI e delle correzioni prima di avviarlo.

Copilot parte dagli strumenti della pagina corrente. Può scoprire altri strumenti abilitati per il contesto selezionato. Le proposte richiedono sempre la tua approvazione.

![Squadre AI](../images/teams-it.png)

![Pannello Copilot](../images/copilot-it.png)

## Preset delle squadre

In Squadre AI crea un preset o una variante che eredita dal padre. Personalizza
solo i campi necessari. Salva le impostazioni, poi apri un progetto e seleziona
**Preset delle squadre del progetto** per scegliere la squadra di ogni attività.
Il piano mostra i ruoli risolti. Le esecuzioni esistenti mantengono la squadra originale.

![Preset delle squadre](../images/team-presets-it.png)

## Area della squadra di progetto

Avvia un’attività dal flusso del progetto o seleziona una funzionalità.
Esamina proposta, rilievi dei revisori e decisione del capo progetto.
Applica la proposta quando è pronta. La cronologia confronta file e ripristina revisioni.

In Squadre AI aggiungi i ruoli dal catalogo e assegnali alle attività.
Il capo progetto decide se proseguire. Impostazioni mostra l’utilizzo dei
provider e i limiti e prezzi configurabili. Ricerca e memoria delle decisioni
sono disponibili nel progetto.

![Catalogo dei ruoli software](../images/team-catalog-it.png)

![Area della squadra](../images/work-it.png)

## Note operative

L’esecutore deve essere in funzione. La verifica nativa richiede un worker nativo configurato separatamente. Mantieni privati i token e usa HTTPS per l’accesso remoto.

## PC di verifica remoti

In Impostazioni registra il PC con le piattaforme installate. Copia il token
mostrato una sola volta e installa il client della release. Il PC interroga
l'API tramite HTTPS ed esegue i test gestiti in Docker. Le piattaforme native
richiedono il worker con VM dedicate.

![PC di verifica](../images/workers-it.png)

In Qualità e test seleziona un progetto ed espandi i risultati. I nomi con
`[flow:ID-FLUSSO]` sono associati ai flussi approvati. I flussi senza test
associati sono segnalati.

![Risultati qualità](../images/quality-it.png)

La guida alla verifica remota nel repository spiega installazione e recupero.

## Rami del disegno

Prima della struttura, apri **Rami e merge del disegno** per creare
un’alternativa. Nel progetto principale esamina l’anteprima e scegli una
versione per ogni conflitto. Il merge richiede una nuova approvazione e
valida dipendenze e flussi di test.

![Anteprima merge del disegno](../images/design-merge-it.png)

## Rami di progetto e voti

Nel progetto con struttura pronta, espandi **Rami di progetto e merge** per
creare un ramo da una revisione salvata. Aprilo per modificarlo. Nel progetto
principale controlla i file in arrivo, risolvi i conflitti e applica il merge.
Unisci prima i test e verifica che falliscano prima di unire il codice.

![Anteprima merge](../images/merge-it.png)

I profili della squadra possono richiedere punteggi dei revisori e soglie per
criterio. Il capo progetto non può approvare una proposta che non supera le soglie.
Le chiamate native agli strumenti si abilitano per le integrazioni AI compatibili.

## Consulenti e ricerca

In Squadre AI aggiungi gli ID dei consulenti al profilo della squadra e imposta
il numero massimo di richieste di ricerca. Il registro delle attività mostra i pareri.
Quando il capo progetto chiede evidenze, controlla la query pubblica prima di
inviarla. Seleziona una fonte, scrivi la conclusione e approvala con un
motivo, oppure rifiuta la richiesta. Poi riprendi l'autopilot.

![Richiesta di ricerca del capo progetto](../images/research-it.png)

La ricerca pubblica richiede una chiave Brave Search opzionale sul server.
Puoi inserire fonti manualmente. Verifica testo fonte confronta l’estratto con la pagina consentita. Valuta l’attendibilità prima di approvare. Il controllo riuscito per il capo progetto viene ripetuto all’approvazione.

## Squadre di accettazione e budget

In Squadre AI, espandi un preset per configurare squadra di accettazione e
budget. Il capo progetto decide dopo i revisori indipendenti. La sessione mostra
la decisione e le prenotazioni di costo quando previste. Prima della prima
proposta puoi selezionare le idee del brainstorming. Ferma l’autopilot prima
di salvare la selezione.

## Ricerca semantica del codice

Configura un modello di embedding nelle Impostazioni e seleziona l’integrazione.
Nel progetto crea l’indice dopo aver verificato i dati inviati al provider.
La ricerca può includere gli indici aggiornati della stessa suite. Abilita il
contesto semantico nelle Impostazioni per usarlo nei task AI. Ricrea l’indice
dopo le modifiche.

![Ricerca semantica del codice](../images/semantic-it.png)

Copilot offre dettatura e lettura vocale nei browser compatibili. La dettatura
compila il messaggio per consentirne la verifica prima dell’invio.

## Connessioni OAuth

Configura i client dei provider e la chiave di cifratura condivisa sul server
API. Nelle Impostazioni seleziona Autorizza e apri la pagina di consenso.
Al termine torna alle Impostazioni e aggiorna lo stato. Disconnetti rimuove
le credenziali OAuth locali. I token statici del server possono restare configurati.

![Connessioni OAuth](../images/oauth-it.png)

## Streaming delle squadre Copilot

Per una squadra Copilot abilita strumenti nativi e streaming su almeno un
modello del ruolo finale. I ruoli precedenti preparano in ordine i suggerimenti
interni. Lo streaming inizia quando hanno terminato. Prima dell'output il router
può riprovare o passare a un altro modello. Dopo l'inizio dell'output un errore
viene segnalato senza ripetere la risposta. Le chiamate aggiuntive possono
comportare costi. Le proposte richiedono ancora la tua approvazione.

![Streaming Copilot](../images/copilot-squad-it.png)

## Checkpoint AI

Cambiare soltanto il modello o la rotta AI riutilizza i checkpoint completati per la stessa revisione e richiesta. Una nuova revisione o un prompt diverso crea un nuovo checkpoint.

Lo storico mostra integrazione, modello configurato e provider del tentativo riuscito. Le voci precedenti possono non avere un’origine.

![Checkpoint del progetto](../images/checkpoints-it.png)

## Lettura delle pagine fonte

In Ricerca e fonti inserisci un URL HTTPS pubblico e seleziona Leggi URL, oppure Leggi pagina su un risultato. Il server deve consentire il dominio. Controlla l’anteprima e seleziona Usa testo pagina per copiarla nelle evidenze. L’approvazione resta un passaggio separato.

![Anteprima fonte](../images/research-page-it.png)

## Scelte prima di applicare

All’avvio dell’Autopilot seleziona Scelte utente → Prima di applicare. Se il capo progetto pone una domanda, rispondi nell’area squadra e riprendi. Una scelta diversa richiede una nuova proposta e valutazione.

![Project choices](../images/project-choices-it.png)

Scegli A ogni ciclo per valutare le alternative dopo ogni decisione del capo progetto. Una risposta diversa richiede una nuova proposta.

![User choices / Scelte utente](../images/round-choices-it.png)

Apri Guida permanente del progetto per aggiornare le preferenze. Le modifiche valgono dal prossimo passo. La cronologia mostra le revisioni usate. Una chiamata in corso conserva la guida iniziale. Non inserire segreti.

![Project guidance / Guida del progetto](../images/project-guidance-it.png)

## Guida del progetto con Copilot

Apri Copilot nel progetto e chiedi di aggiornare la guida permanente.
Espandi Anteprima modifiche per confrontare i testi. Applica o rifiuta la
proposta. Annulla ripristina il testo precedente se non ci sono altre modifiche.
La nuova guida viene usata dal prossimo passo di lavoro.

![Proposta della guida con Copilot](../images/copilot-guidance-it.png)

## Proposte per le squadre con Copilot

Chiedi a Copilot di cambiare un preset delle squadre del progetto. Apri
Anteprima modifiche per confrontare le attività selezionate. Applica o rifiuta
la proposta. Annulla è disponibile fino alla modifica successiva. Le esecuzioni
esistenti mantengono la squadra originale.

![Proposta per la squadra del progetto](../images/copilot-team-selection-it.png)

## Preset globali con Copilot

Apri AI teams o Impostazioni e chiedi a Copilot di cambiare un preset globale
o il valore predefinito. Controlla le sezioni modificate, poi applica o rifiuta
la proposta. Annulla è disponibile finché le impostazioni restano invariate.
Se rimuovi un preset, potrebbe essere necessario aggiornare i progetti.

![Proposta per i preset globali](../images/copilot-preset-catalog-it.png)

## Stakeholder del progetto

Nell’area della squadra apri Stakeholder del progetto per aggiungere ruoli
fittizi, obiettivi e vincoli. Salva l’elenco per usarlo dal prossimo passo.
La cronologia della sessione mostra le revisioni utilizzate. Evita dati
personali e segreti. Copilot può proporre un nuovo elenco. Apri Anteprima
modifiche prima di applicare o rifiutare. Annulla è disponibile finché
l’elenco non viene modificato di nuovo.

![Project stakeholders](../images/project-stakeholders-it.png)

## Revisione degli artefatti

Seleziona un artefatto del progetto e il testo in Testo dell’artefatto.
Scegli Annota selezione per aggiungere un commento. Da Discussioni di
revisione puoi rispondere, risolvere, riaprire, rinviare o scartare una discussione. Se il file
cambia, la discussione viene segnalata come superata. Copilot può proporre
un commento da approvare. Annulla è disponibile finché la discussione
approvata non viene modificata.

![Artifact review](../images/artifact-review-it.png)

## Filtrare e aggiornare le discussioni

Apri Discussioni di revisione del progetto. Filtra per artefatto, stato o tag,
poi scegli Seleziona pagina o Seleziona tutti i risultati. Scegli il nuovo
stato e aggiorna la selezione. Puoi modificare fino a 100 discussioni insieme.
Una modifica in conflitto lascia invariato l’intero gruppo. Copilot può
proporre le stesse modifiche e annullarle finché le discussioni restano invariate.

Ogni aggiornamento multiplo verifica insieme le revisioni selezionate.
Se una revisione è cambiata, l’intero aggiornamento viene rifiutato.
Ricarica le discussioni prima di selezionarle di nuovo.

![Review batches](../images/annotation-batch-it.png)

## Tracce delle richieste AI

Apri Impostazioni ed espandi Tracce delle richieste. Seleziona una richiesta
per vedere destinazioni e tentativi. Un nuovo tentativo è indicato quando
il router lo prevede. Un tentativo inviato è stato passato al client HTTP.
Lo streaming può cambiare destinazione prima dell’output. L’elenco mostra le ultime
200 richieste, inclusi i gruppi di embedding.

![Tracce delle richieste AI](../images/ai-request-traces-it.png)

Una richiesta interrotta mostra l’ultimo segnale e l’ora del recupero.
Un tentativo in attesa potrebbe essere arrivato al provider. L’esito è
sconosciuto e il recupero non ripete l’invio.

![Richiesta interrotta](../images/ai-trace-recovery-it.png)


## Consultare il routing AI con Copilot

Apri Impostazioni o Squadre AI e chiedi a Copilot di spiegare un percorso.
Il lettore mostra le destinazioni ordinate, le capacità dei modelli e le
destinazioni dei ruoli. Mostra anche il percorso di analisi usato quando quello
Copilot è vuoto. Per modificare un percorso, controlla la proposta prima di
applicarla. In Impostazioni puoi disabilitare il lettore nell’elenco strumenti.

![Strumento di routing AI](../images/copilot-ai-routing-it.png)

## Decisioni di revisione con Copilot

Seleziona un progetto e chiedi a Copilot i criteri di valutazione o le decisioni
del capo progetto. I criteri mostrano la politica per una nuova esecuzione.
Le decisioni salvate mostrano esito e punteggio per ogni ciclo. Per registrare
una nota, chiedi una proposta con argomento, stato e motivo. Applica o rifiuta
la proposta. Annulla rimuove la nota dal contesto futuro. Gli esiti delle
esecuzioni restano invariati.

![Proposta di decisione](../images/copilot-project-decision-it.png)

## Confronto assistito delle versioni

In Cronologia versioni scegli una revisione iniziale e una di confronto.
Seleziona un file modificato per vedere entrambe le versioni. Scrivi le
istruzioni per chiedere una spiegazione AI o proporre la rigenerazione di un
file di test o codice compatibile. Controlla la proposta prima di applicarla.
Ripeti le verifiche dopo le modifiche. Ferma l’autopilot prima di applicare o annullare.

![Confronto versioni](../images/version-review-it.png)

## Rigenerare un file con Copilot

Seleziona un progetto e chiedi a Copilot di confrontare le revisioni o
rigenerare un file sorgente o di test da una revisione precedente.
La richiesta invia entrambe le versioni e le istruzioni al provider di
implementazione. Controlla l’anteprima prima di applicare la proposta.
Puoi rifiutarla o annullarla se la revisione del progetto non è cambiata.

![Proposta file di Copilot](../images/copilot-version-review-it.png)

## Gestire la conservazione della cronologia AI

Nelle impostazioni apri Conservazione cronologia AI. Scegli il periodo e
visualizza i record eliminabili. Seleziona i record e digita la frase di
conferma. L’eliminazione è permanente e può rimuovere collegamenti dai
checkpoint. Salva prima i record necessari. Le richieste attive sono protette.

![Conservazione cronologia AI](../images/ai-history-retention-it.png)

## Ordine dei provider di ricerca

La ricerca pubblica mostra l’ordine dei provider prima di inviare la query.
Un errore recuperabile può inviare la stessa query al provider successivo.
Controlla che la query non contenga dati riservati. I risultati indicano il
provider. Il server deve abilitare esplicitamente Tavily con la sua chiave.

## Preferenze Autopilot salvate

Imposta le opzioni nel flusso di lavoro e salva le preferenze Autopilot.
Ricarica le preferenze per scartare le modifiche locali. Copilot può proporre
modifiche da approvare. Le sessioni esistenti conservano le proprie opzioni.
L’avvio usa i valori visualizzati, comprese le modifiche non salvate.

![Preferenze Autopilot](../images/autopilot-preferences-it.png)

## Valutazione delle fonti

In Ricerca e fonti apri la valutazione della fonte. Valuta autorevolezza,
pertinenza, attualità e riscontro, seleziona le fonti di confronto e motiva
il giudizio. Il salvataggio non approva la conclusione.

![Valutazione attendibilità fonte](../images/research-assessment-it.png)

## Tokenizer dei modelli

Nelle impostazioni scegli separatamente i tokenizer per chat ed embedding.
La modalità automatica riconosce alcuni modelli. Per un deployment personalizzato
seleziona la codifica corrispondente se la conosci. L’utilizzo mostra il metodo
di stima. La struttura dei messaggi resta stimata.

![Model tokenizers / Tokenizer dei modelli](../images/model-tokenizers-it.png)

## Impostazioni e costi con Copilot

Apri Impostazioni e Copilot. Scegli il suggerimento sui costi o chiedi
l’utilizzo per modello o giorno. Il lettore mostra i tentativi conservati e
distingue prezzi e token mancanti. Non modifica budget o credenziali.

![Copilot settings](../images/copilot-settings-insights-it.png)

## Valutare il lavoro esistente

Nello spazio della squadra apri Valuta il lavoro esistente, seleziona un
risultato salvato e avvia la valutazione. Consulta il verdetto e i rilievi
nella sessione. La valutazione non applica modifiche.

![Project evaluation](../images/project-evaluation-it.png)

## Completare un disegno salvato

Nello spazio della squadra seleziona Completa il disegno quando il disegno
attende approvazione. Scegli una funzionalità per aggiungere sottofunzionalità
al suo interno. I campi e l’ordine esistenti restano invariati. Valuta le aggiunte.

![Design completion](../images/design-completion-it.png)

## Risolvere i rilievi del disegno

Apri una valutazione del disegno relativa alla revisione corrente. Seleziona
i rilievi da affrontare e crea una proposta di risoluzione. Esamina la
revisione indipendente prima di applicare la proposta. La valutazione originale
rimane disponibile.

![Rilievi del disegno](../images/design-resolution-it.png)

## Completare i campi del disegno

Quando il disegno attende approvazione, seleziona Completa i campi del disegno
per proporre altri criteri di accettazione, flussi di test o dipendenze. Le
voci esistenti e la struttura restano invariate. Esamina la proposta prima
di applicarla.

![Completamento campi](../images/design-field-completion-it.png)

## Rifinire o riscrivere il disegno

Seleziona l’ambito del progetto o della funzionalità, apri Rifinisci o
riscrivi il disegno e inserisci un obiettivo. La rifinitura conserva la
struttura. La riscrittura può riorganizzare le funzionalità mantenendo gli ID.
Esamina la proposta prima di applicarla.

![Revisione del disegno](../images/design-revision-it.png)

## Lavorare sui file selezionati

Quando scaffold, test o codice attendono la verifica, apri Lavora sui file
selezionati. Filtra e seleziona i file salvati, poi valuta, completa in coda,
rifinisci o riscrivi. Per rifinire o riscrivere indica un obiettivo. Apri una
valutazione corrente per scegliere rilievi e file da risolvere. Esamina la
proposta prima di applicarla e ripeti la verifica prevista dal flusso.

![Lavoro sui file selezionati](../images/artifact-work-it.png)
