# Lavorare al Gaming Center

[English](CONTRIBUTING.md)

Il codice, i suoi commenti e il diario sono in italiano.

## Compilarlo

Serve l'SDK di .NET 10. Si compila anche da Linux.

```
dotnet test prove
dotnet publish src/App -c Release -o consegna/programma
```

Dopo, su Windows, si fa l'installatore con [Inno Setup](https://jrsoftware.org/isinfo.php) 6.7 o più nuovo. `ISCC` è il suo compilatore e sta nella sua cartella, `NUMERO` è la versione scritta in `Directory.Build.props`:

```
ISCC /DVersione=NUMERO installatore\gaming-center.iss
```

Il risultato è `consegna\GamingCenter-Setup.exe`.

## Vedere le pagine in un browser

```
python prove/steam_finto.py ../steam-finto
dotnet run --project src/Banco -- ../steam-finto
```

Il primo comando crea una cartella di Steam finta, con giochi veri. Il secondo mette su http://127.0.0.1:5177 le stesse pagine del programma, con Windows, winget e Claude finti: apri quell'indirizzo nel browser. Funziona anche su Linux.

## Cosa c'è nelle cartelle

| Cartella | Cosa c'è |
| --- | --- |
| `src/Motore` | Steam, negozio, catalogo, fila delle installazioni, screenshot, avvisi, assistente, lingue. Non dipende da Windows |
| `src/App` | La finestra, e tutto quello che si chiede a Windows. In `web` ci sono le pagine |
| `src/Banco` | Le stesse pagine in un browser |
| `installatore` | Il programma di installazione, con i suoi disegni |
| `immagini` | Le immagini del README |
| `licenze` | Le licenze che chi fa i pezzi non mette già nei suoi pacchetti |
| `novita` | Le note di ogni versione, nelle due lingue |
| `prove` | Le prove del motore, e `finestra.py` che usa il programma vero su un Windows vero |

## Aggiungere un programma

Basta una riga in [`src/Motore/catalogo.json`](src/Motore/catalogo.json), nel suo gruppo:

```json
{ "id": "obs", "nome": "OBS Studio", "testo": "Dirette su Twitch e YouTube, e registrazioni.", "winget": "OBSProject.OBSStudio", "avvio": ["OBS Studio"], "cerca": "streaming diretta live registra record", "sito": "https://obsproject.com" }
```

L'inglese di `testo` e di `perdi` va in [`src/Motore/inglese.json`](src/Motore/inglese.json), nel gruppo `catalogo`. Se `sito` o `pagina` sono in italiano, l'indirizzo inglese va in `indirizzi`.

| Campo | Cos'è |
| --- | --- |
| `id` | Il suo nome nel catalogo, solo lettere minuscole e numeri. Serve sempre |
| `nome` | Come si chiama. Serve sempre |
| `testo` | A cosa serve, in italiano, con il punto alla fine. Serve sempre |
| `sito` | Il suo sito ufficiale. Serve sempre |
| `winget` | L'identificativo su winget. Senza, il programma si prende dal suo sito o dal Microsoft Store |
| `avvio` | Come si chiama nel menu Start: serve se non ci sono `pagina` o `traccia`. L'asterisco vale per qualunque seguito |
| `cerca` | Giochi e parole che portano qui nella ricerca, nelle due lingue |
| `logo` | L'indirizzo del logo, pubblicato da chi fa il programma o da Flathub per lui |
| `daSolo` | `true` se si aggiorna da solo: winget darebbe un falso allarme, quindi fra gli aggiornamenti non compare |
| `pagina` | L'indirizzo di un servizio che vive nel browser: non si installa, si apre |
| `negozio` | Il suo codice nel Microsoft Store, per quello che winget non può installare |
| `scheda` | Si mostra solo a chi ha una scheda video di questa marca: `nvidia`, `amd` o `intel` |
| `guida` | Una pagina che spiega come si prepara, se installarlo non basta |
| `perdi` | Cosa si perde a disinstallarlo, quando non è solo lui |
| `regioni` | I pacchetti delle altre regioni, ognuno con i suoi Paesi: `{ "RiotGames.Valorant.KR": "KR" }` |
| `comando` | Il comando che winget crea, per i programmi senza voce nel menu Start |
| `file` | Dove finisce il programma, per i pochi che non stanno né nel menu Start né fra i comandi |
| `traccia` | Il file che dice che c'è, per quelli che servono solo ad altri programmi e non si aprono |
| `cartella` | Dove installarlo, per i pochi che non sanno scegliere da soli |

## Le frasi

Sono scritte in italiano nel punto in cui servono, e `inglese.json` dice come si dicono in inglese. `python prove/parole.py` trova quelle che mancano e quelle che non servono più.

## Le prove su Windows

A ogni modifica del codice GitHub costruisce il programma, lo fa esaminare a Defender e lo installa come farebbe una persona. Poi passa per tutte le pagine nelle due lingue, lo lascia in background, installa, aggiorna e toglie un programma, e prova anche ad aggiornare il Gaming Center dalla versione uscita prima e a disinstallarlo. Se cambiano solo i file `.md` non parte.

Da **Actions**, con **Run workflow**, si lanciano anche a mano:

- **Costruisci e prova** accetta gli `id` dei programmi del catalogo da installare e togliere;
- **Censimento dei programmi** installa quelli di winget e scrive come si chiamano nel menu Start, per sapere cosa mettere in `avvio`.

## Far uscire una versione

1. Il numero nuovo va in `Directory.Build.props`, `src/App/app.manifest` e `src/Motore/Centro.cs`: una prova controlla che sia uguale dappertutto.
2. Le note vanno in `novita/NUMERO.md`, in inglese e in italiano, e la versione nuova va in cima a `CHANGELOG.md` e a `CHANGELOG.it.md`.
3. Da **Actions**, **Costruisci e prova**, si preme **Run workflow** con la spunta su «Se le prove vanno tutte bene, fa uscire questa versione».
