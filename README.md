# Gaming Center per Windows

I tuoi giochi, i programmi per giocare e gli assistenti IA in una finestra sola. È il fratello del Gaming Center di [NeferOS](https://github.com/Neferion/neferos), e questo è il primo prototipo.

Fatto da Neferion & Claude AI

## Cosa fa

- **I tuoi giochi**: quelli di Steam, con copertine, tempo di gioco e spazio occupato. Si avviano, si installano e si tolgono da qui, e il trailer parte dietro al gioco scelto.
- **Screenshot**: un album per gioco, con quelli di Steam, della NVIDIA App, di AMD, di Xbox Game Bar, dei giochi che hanno un tasto loro e delle cartelle che si aggiungono. Quelli in HDR (`.jxr`) si vedono con le luci giuste.
- **Scopri**: i più giocati, i più venduti in Italia, gli sconti e le novità di Steam, con prezzi, recensioni, foto e trailer.
- **Negozi, strumenti, emulatori e cloud gaming**: 55 voci. Quelle che stanno su winget si installano, si aggiornano e si disinstallano con un clic; le altre portano al sito ufficiale.
- **Assistenti IA**: Claude dentro la finestra, che vede i giochi e i programmi del PC e propone pulsanti da premere, più le app di Claude, ChatGPT e Gemini.
- **Background**: quando si riduce o si chiude chiede se restare vicino all'orologio. Da lì le installazioni vanno avanti, i giochi si avviano dal menu dell'icona, e Windows avvisa quando qualcosa finisce o un programma ha una versione nuova.
- **Tastiera e controller**: frecce o levetta per muoversi, A conferma, B torna indietro, LB e RB cambiano sezione, Y cerca. `Ctrl K` apre la ricerca.

Non fa ancora: le librerie di Epic, GOG, Xbox e degli altri negozi, e le ottimizzazioni di Windows per i giochi.

## Provarlo

Serve Windows 11, o Windows 10 dalla 2004 in poi, a 64 bit. Winget non serve, perché il suo motore è dentro il programma; WebView2 di solito c'è già. Le prove girano su Windows Server 2025, che ha lo stesso cuore di Windows 11 24H2; su Windows 10 non è ancora stato provato.

`GamingCenter.exe` è un file solo e non si installa. Non è firmato: la prima volta Windows avvisa, e si va avanti da **Ulteriori informazioni**, **Esegui comunque**.

Se una versione di prima è rimasta in background, aprendo la nuova le lascia il posto da sola (dalla 0.2 in poi).

L'ultima versione sta nelle [esecuzioni di «Costruisci e prova»](../../actions/workflows/costruisci.yml), fra gli Artifacts.

## Cosa esce dal PC

- Steam riceve i numeri dei giochi di cui servono foto, trailer e prezzi. La password di Steam qui non serve mai.
- Winget parla con i server di Microsoft e con chi pubblica i programmi, come dal prompt.
- Anthropic riceve le domande a Claude e l'elenco dei giochi e dei programmi, solo se si mette una chiave API e si fa una domanda.
- I loghi dei programmi arrivano una volta sola da chi li pubblica, quasi sempre Flathub.

Il programma non raccoglie statistiche. WebView2, il motore di Edge che disegna la finestra, può parlare con Microsoft per conto suo.

Impostazioni, copertine, miniature, chiave e diario stanno in `%LOCALAPPDATA%\GamingCenter`. La chiave è cifrata per l'utente di Windows che l'ha messa: copiata altrove non si legge. Nel registro c'è solo il nome con cui si presentano le notifiche, in `HKCU\Software\Classes\AppUserModelId\Neferion.GamingCenter`. Per toglierlo basta cancellare l'exe, quella cartella e quella chiave.

Gli screenshot si leggono e basta: il programma non li sposta, non li copia e non li manda a nessuno.

## Aggiungere un programma

Una riga in [`src/Motore/catalogo.json`](src/Motore/catalogo.json). Il significato di ogni campo è in [`Catalogo.cs`](src/Motore/Catalogo.cs).

```json
{ "id": "obs", "nome": "OBS Studio", "testo": "Dirette su Twitch e YouTube, e registrazioni.", "winget": "OBSProject.OBSStudio", "avvio": ["OBS Studio"], "sito": "https://obsproject.com" }
```

## Lavorarci

Serve l'SDK di .NET 10. Si costruisce anche da Linux.

```
dotnet test prove
dotnet publish src/App -c Release -o consegna
```

| Cartella | Cosa c'è |
| --- | --- |
| `src/Motore` | Steam, negozio, catalogo, fila delle installazioni, screenshot, avvisi, assistente. Non dipende da Windows |
| `src/App` | La finestra, e tutto quello che si chiede a Windows. In `web` ci sono le pagine |
| `src/Banco` | Le stesse pagine in un browser, con Windows, winget e Claude finti: `dotnet run --project src/Banco -- CARTELLA_DI_STEAM` |
| `prove` | Le prove del motore, e `finestra.py` che usa il programma vero su un Windows vero |

A ogni push GitHub costruisce il programma e lo apre su Windows come farebbe una persona: l'exe da solo in una cartella, senza diritti di amministratore. Gira le pagine, lo lascia in background, e installa, aggiorna e toglie un programma. Per provarne un altro si avvia a mano «Costruisci e prova» e si scrive il suo `id`.

## Di chi sono le cose

Immagini, trailer e prezzi vengono da Steam e restano di chi li ha fatti: il programma li mostra, non li contiene. I caratteri sono [Inter](https://rsms.me/inter/) e una versione ridotta di Federo, rinominata come chiede la sua licenza (OFL, in `src/App/web/caratteri`). I trailer usano [hls.js](https://github.com/video-dev/hls.js) (Apache 2.0). Il motore delle installazioni è quello di [winget](https://github.com/microsoft/winget-cli) (MIT).
