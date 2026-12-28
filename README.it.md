# Gaming Center per Windows

[English](README.md)

I tuoi giochi, i programmi per giocare e gli assistenti IA in una finestra sola. In italiano e in inglese.

**[Scarica Gaming Center](https://github.com/Neferion/GamingCenter-Windows/releases/latest)** (Windows 10 o 11, 64 bit)

![La pagina Strumenti, con i programmi da installare, aggiornare e aprire](immagini/strumenti.png)

Fatto da Neferion & Claude AI. È il fratello del Gaming Center di [NeferOS](https://github.com/Neferion/neferos).

## Cosa fa

- **I tuoi giochi**: quelli di Steam, con copertine, tempo di gioco e spazio occupato. Si avviano, si installano e si tolgono da qui, e il trailer parte dietro al gioco scelto.
- **Screenshot**: un album per gioco, con quelli di Steam, della NVIDIA App, di AMD, di Xbox Game Bar, dei giochi che hanno un tasto loro e delle cartelle che si aggiungono. Quelli in HDR (`.jxr`) si vedono con le luci giuste.
- **Scopri**: i più giocati, i più venduti nel tuo Paese, gli sconti e le prossime uscite di Steam, con prezzi, recensioni, immagini e trailer.
- **Negozi, mod e addon, strumenti, emulatori e cloud gaming**: 76 voci. Quelle che stanno su winget si installano, si aggiornano e si disinstallano con un clic, insieme a quello che gli serve per funzionare, come .NET; le altre portano al sito ufficiale. Dove chi fa il gioco può punire chi usa un programma, sta scritto lì accanto.
- **Driver della scheda video**: quello che c'è, l'ultimo che NVIDIA o AMD hanno pubblicato per quella scheda, e dove prenderlo.
- **Assistenti IA**: Claude dentro la finestra, che vede i giochi e i programmi del PC e propone pulsanti da premere, più le app di Claude, ChatGPT, Gemini e Copilot.
- **Background**: quando si riduce o si chiude chiede se restare vicino all'orologio. Da lì le installazioni vanno avanti, i giochi si avviano dal menu dell'icona, e Windows avvisa quando qualcosa finisce o un programma ha una versione nuova.
- **Tastiera e controller**: frecce o levetta per muoversi, A conferma, B torna indietro, LB e RB cambiano sezione, Y cerca. `Ctrl K` apre la ricerca.

Non fa ancora: le librerie di Epic, GOG e Xbox, e le ottimizzazioni di Windows per i giochi.

## Installarlo

Si apre `GamingCenter-Setup.exe`. Installa solo per chi lo apre, in `%LOCALAPPDATA%\Programs\Gaming Center`, senza diritti di amministratore. Per aggiornare si apre quello nuovo: le impostazioni restano. Si toglie dalle Impostazioni di Windows, in **App installate**.

Serve Windows 11, o Windows 10 dalla 2004 in poi. Winget non serve, perché il suo motore è dentro il programma, e WebView2 di solito c'è già. Le prove girano su Windows Server 2025, che ha lo stesso cuore di Windows 11 24H2. Su Windows 10 non è ancora stato provato.

La lingua è quella di Windows. Si cambia dalle **Impostazioni**.

Se qualcosa non va, [apri una segnalazione](https://github.com/Neferion/GamingCenter-Windows/issues) e allega il diario, che si apre dalle **Impostazioni**. Prima dagli un'occhiata: può contenere nomi di cartelle del tuo PC.

### L'avviso di Windows

Il programma non è firmato, quindi il browser può dire che il file si scarica di rado, e Windows che l'editore è sconosciuto. Se l'hai scaricato da questa pagina, scegli **Ulteriori informazioni** e poi **Esegui comunque**. Quell'avviso lo toglie solo la firma di un editore verificato.

Quello che hai scaricato si può controllare: accanto a ogni file, nella pagina della versione, GitHub mostra il suo SHA-256, e ogni versione la costruisce GitHub dal codice che vedi qui. [`prove/antivirus.ps1`](prove/antivirus.ps1) controlla ogni costruzione:

- i pezzi di .NET, di WebView2 e di winget restano file interi, con la firma di Microsoft; senza firma ci sono solo i nostri tre;
- niente che si scompatta di nascosto, che chiede diritti di amministratore o che parte con Windows;
- Microsoft Defender guarda l'installatore e il programma, con le definizioni del giorno.

## Cosa esce dal PC

- Steam riceve i numeri dei giochi di cui servono immagini, trailer e prezzi, la lingua e il Paese. La password di Steam qui non serve mai.
- Winget parla con i server di Microsoft e con chi pubblica i programmi, come dal prompt. Installando un programma da qui se ne accettano le condizioni di licenza, come con `winget install --accept-package-agreements`.
- NVIDIA o AMD, secondo la scheda video, ricevono il nome della scheda e di Windows, per dire qual è l'ultimo driver.
- A GitHub si chiede se è uscita una versione nuova del Gaming Center. Da solo non la scarica e non la installa.
- Anthropic riceve le domande a Claude e gli elenchi dei giochi e dei programmi, solo se si mette una chiave API e si fa una domanda.
- I loghi dei programmi arrivano una volta sola da chi li pubblica, quasi sempre Flathub.

Il programma non raccoglie statistiche. WebView2, il motore di Edge che disegna la finestra, può parlare con Microsoft per conto suo.

Impostazioni, copertine, miniature, chiave e diario stanno in `%LOCALAPPDATA%\GamingCenter`. La chiave è cifrata per l'utente di Windows che l'ha messa: copiata altrove non si legge. Gli screenshot si leggono e basta: il programma non li sposta, non li copia e non li manda a nessuno.

## Lavorarci

Serve l'SDK di .NET 10. Si costruisce anche da Linux.

```
dotnet test prove
dotnet publish src/App -c Release -o consegna/programma
```

L'installatore si fa su Windows, con [Inno Setup](https://jrsoftware.org/isinfo.php) 6.7 o più nuovo: `ISCC /DVersione=1.0 installatore\gaming-center.iss`.

| Cartella | Cosa c'è |
| --- | --- |
| `src/Motore` | Steam, negozio, catalogo, fila delle installazioni, screenshot, avvisi, assistente, lingue. Non dipende da Windows |
| `src/App` | La finestra, e tutto quello che si chiede a Windows. In `web` ci sono le pagine |
| `src/Banco` | Le stesse pagine in un browser, con Windows, winget e Claude finti: `dotnet run --project src/Banco -- CARTELLA_DI_STEAM` |
| `installatore` | Il programma di installazione, con i suoi disegni |
| `prove` | Le prove del motore, e `finestra.py` che usa il programma vero su un Windows vero |

**Per aggiungere un programma** basta una riga in [`src/Motore/catalogo.json`](src/Motore/catalogo.json), con il testo in italiano, e l'inglese in [`src/Motore/inglese.json`](src/Motore/inglese.json). Il significato di ogni campo è in [`Catalogo.cs`](src/Motore/Catalogo.cs).

```json
{ "id": "obs", "nome": "OBS Studio", "testo": "Dirette su Twitch e YouTube, e registrazioni.", "winget": "OBSProject.OBSStudio", "avvio": ["OBS Studio"], "sito": "https://obsproject.com" }
```

**Le frasi** sono scritte in italiano dove servono, e `inglese.json` dice come si dicono in inglese. `python prove/parole.py` trova quelle che mancano.

A ogni push GitHub costruisce il programma, lo fa guardare a Defender e lo installa come farebbe una persona. Gira le pagine in tutte e due le lingue, lo lascia in background, installa, aggiorna e toglie un programma, e alla fine aggiorna e disinstalla anche lui.

## Licenze

Il codice ha licenza [Apache 2.0](LICENSE). Le icone, lo sfondo e i disegni dell'installatore sono di Neferion & Claude AI, con licenza [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/deed.it).

Dentro il programma ci sono [.NET](https://github.com/dotnet/runtime) e [winget](https://github.com/microsoft/winget-cli) (MIT), [WebView2](https://learn.microsoft.com/microsoft-edge/webview2/) (BSD), [hls.js](https://github.com/video-dev/hls.js) (Apache 2.0), [Inter](https://rsms.me/inter/) e una versione ridotta di Federo, rinominata come chiede la sua licenza (OFL). Le loro licenze si installano con lui, in `licenses`.

Immagini, trailer e prezzi dei giochi vengono da Steam e restano di chi li ha fatti: il programma li mostra, non li contiene. Gaming Center è un progetto indipendente, non affiliato né approvato da Valve, Microsoft, NVIDIA, AMD, Anthropic o da chi fa i programmi che elenca. Nomi e loghi appartengono ai rispettivi proprietari.
