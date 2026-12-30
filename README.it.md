# Gaming Center per Windows

[English](README.md)

I tuoi giochi, i programmi per giocare e gli assistenti IA in una finestra sola. In italiano e in inglese.

Fatto da Neferion & Claude AI. È il fratello del Gaming Center di [NeferOS](https://github.com/Neferion/neferos).

**[Scarica Gaming Center](https://github.com/Neferion/GamingCenter-Windows/releases/latest)** (Windows 10 o 11, 64 bit)

[Changelog](CHANGELOG.it.md): cosa è cambiato in ogni versione.

![La pagina Strumenti, con i programmi da installare, aggiornare e aprire](immagini/strumenti.png)

## Cosa fa

- **I tuoi giochi**: quelli di Steam, con copertine, tempo di gioco e spazio occupato. Da qui li avvii, li installi e li togli, e dietro a quello scelto parte il trailer, se in Windows le animazioni sono accese. Con Steam aperto vedi anche cosa sta scaricando.
- **Screenshot**: un album per gioco. Li trova dove li lasciano Steam, la NVIDIA App, AMD, Xbox Game Bar e i giochi che hanno un tasto loro, più le cartelle che aggiungi tu. Quelli in HDR (`.jxr`) si vedono con le luci giuste.
- **Scopri**: i giochi più giocati, i più venduti nel tuo Paese, le offerte e le prossime uscite di Steam, con prezzi, recensioni, immagini e trailer.
- **Negozi, mod e addon, strumenti, emulatori e cloud gaming**: più di 70 voci. Quelle su winget si installano da qui, insieme a quello che serve per farle funzionare, come .NET, e sempre da qui si aggiornano e si disinstallano. Le altre ti portano al sito ufficiale o al Microsoft Store. Se un programma può costarti l'account di un gioco, c'è scritto.
- **Driver della scheda video**: quello che hai, l'ultimo che NVIDIA o AMD hanno pubblicato per la tua scheda, e dove prenderlo.
- **Assistenti IA**: Claude dentro la finestra, che vede i giochi e i programmi del PC e ti propone i pulsanti da premere, più le app di Claude, ChatGPT, Gemini e Copilot.
- **Background**: quando riduci o chiudi la finestra, ti chiede se restare vicino all'orologio. Da lì le installazioni vanno avanti, i giochi partono dal menu dell'icona, e Windows ti avvisa quando qualcosa finisce o esce una versione nuova.
- **Tastiera e controller**: frecce o levetta per muoverti, A per confermare, B per tornare indietro, LB e RB per cambiare sezione, Y per cercare. Dalla tastiera la ricerca si apre con `Ctrl K`.

Per ora non mostra le librerie di Epic, GOG e Xbox, e non ottimizza Windows per i giochi.

## Come si installa

Apri `GamingCenter-Setup.exe`. Si installa solo per te, in `%LOCALAPPDATA%\Programs\Gaming Center`, senza diritti di amministratore. Per aggiornarlo apri l'installatore nuovo: le impostazioni restano. Per toglierlo vai nelle Impostazioni di Windows, in **App installate** (su Windows 10 si chiama **App e funzionalità**).

Serve Windows 11, o Windows 10 dalla versione 2004 in poi. Winget non serve, perché il suo motore è dentro il programma. WebView2 di solito c'è già: se manca, il programma te lo dice e ti apre la pagina di Microsoft da cui scaricarlo. Le prove girano su Windows Server 2025, che ha lo stesso cuore di Windows 11 24H2. Su Windows 10 non è ancora stato provato.

Se Windows è in italiano parte in italiano, altrimenti in inglese. La lingua si cambia dalle **Impostazioni**.

Se qualcosa non va, [apri una segnalazione](https://github.com/Neferion/GamingCenter-Windows/issues) e allega il diario, `diario.txt`: lo trovi in **Impostazioni**, alla voce **Diario**, premendo **Apri la cartella**. Prima dagli un'occhiata: può contenere nomi di cartelle del tuo PC e di giochi che hai.

### L'avviso di Windows

Il programma non è firmato, e finora l'hanno scaricato in pochi. Per questo il browser può dire che il file si scarica di rado, e Windows può fermarlo con «PC protetto da Windows». Se l'hai scaricato da questa pagina, scegli **Ulteriori informazioni** e poi **Esegui comunque**. L'avviso sparisce da solo quando quella versione l'hanno installata in tanti, e con la versione dopo si ricomincia.

Puoi controllare quello che hai scaricato: nella pagina della versione, accanto a ogni file, GitHub mostra il suo SHA-256. Quello del tuo lo calcola PowerShell, con `Get-FileHash GamingCenter-Setup.exe` nella cartella in cui sta: a parte le maiuscole, devono essere uguali. Ogni versione la costruisce GitHub, dal codice che vedi qui.

Dentro non c'è niente di nascosto:

- i pezzi di .NET, di WebView2 e di winget sono file interi, con la firma di Microsoft. Senza firma ci sono solo i nostri tre;
- il programma non scompatta altro di nascosto, non chiede diritti di amministratore e non parte insieme a Windows. Se un programma che installi da qui vuole quei diritti, il permesso lo chiede il suo installatore.

Ogni volta che GitHub costruisce il programma, [`prove/antivirus.ps1`](prove/antivirus.ps1) controlla le firme e fa esaminare l'installatore e il programma a Microsoft Defender con le definizioni del giorno.

## Cosa esce dal PC

- **Steam** riceve i numeri dei giochi di cui servono immagini, trailer, prezzi e notizie, quello che scrivi nella ricerca, la lingua e il Paese. La tua password di Steam qui non serve mai.
- **Winget** parla con i server di Microsoft e con chi pubblica i programmi, come quando lo usi dal prompt. Se installi un programma da qui ne accetti le condizioni di licenza, come con `winget install --accept-package-agreements`.
- **NVIDIA o AMD**, a seconda della tua scheda video, vedono di quale modello chiedi l'ultimo driver. NVIDIA riceve anche se hai Windows 10 o 11.
- **GitHub** dice se è uscita una versione nuova del Gaming Center. Il programma ti avvisa e basta: non la scarica e non la installa da solo.
- **Anthropic** entra in gioco solo se metti una chiave API e fai una domanda a Claude. Riceve la domanda, il tuo Paese e com'è fatto il PC: processore, scheda video, driver, memoria e versione di Windows. Se servono per rispondere, anche l'elenco dei tuoi giochi, con quanto e quando ci hai giocato, e quali programmi del catalogo hai.
- **I loghi dei programmi** arrivano dai siti di chi li fa, da GitHub o da Flathub, e si riscaricano al massimo una volta al mese.

Il programma non raccoglie statistiche. WebView2, il motore di Edge che disegna la finestra, può parlare con Microsoft per conto suo.

Impostazioni, dati dei giochi, loghi, miniature, chiave API e diario stanno in `%LOCALAPPDATA%\GamingCenter`. La chiave va solo ad Anthropic, ed è cifrata per il tuo utente di Windows: copiata altrove non si legge. Gli screenshot si leggono e basta: il programma non li sposta, non li modifica e non li manda a nessuno.

## Lavorarci

Come si compila, come si aggiunge un programma e dove stanno le frasi in inglese è scritto in [CONTRIBUTING.it.md](CONTRIBUTING.it.md).

## Licenze

Il codice ha licenza [Apache 2.0](LICENSE). Chi lo ridistribuisce, anche modificato, deve riportare quello che c'è scritto in [NOTICE](NOTICE), cioè chi l'ha fatto. Le icone, lo sfondo e i disegni dell'installatore sono di Neferion & Claude AI, con licenza [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/deed.it).

Dentro il programma ci sono [.NET](https://github.com/dotnet/runtime) e [winget](https://github.com/microsoft/winget-cli) (MIT), i due file che collegano .NET a Windows ([licenza di Windows SDK](https://learn.microsoft.com/legal/windows-sdk/license)), [WebView2](https://learn.microsoft.com/microsoft-edge/webview2/) (BSD), [hls.js](https://github.com/video-dev/hls.js) (Apache 2.0), [Inter](https://rsms.me/inter/) e una versione ridotta di Federo, rinominata come chiede la sua licenza (OFL). Le loro licenze si installano insieme al programma, nella cartella `licenses`.

Immagini, trailer e prezzi dei giochi vengono da Steam e restano di chi li ha fatti: il programma li mostra, non li contiene. Gaming Center è un progetto indipendente, non affiliato né approvato da Valve, Microsoft, NVIDIA, AMD, Anthropic o da chi fa i programmi che elenca. Nomi e loghi appartengono ai rispettivi proprietari.
