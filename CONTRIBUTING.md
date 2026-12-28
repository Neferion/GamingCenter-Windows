# Working on Gaming Center

[Italiano](CONTRIBUTING.it.md)

The code, its comments and the log are in Italian. Everything you need to find your way around is here.

## Building it

You need the .NET 10 SDK. It builds on Linux too.

```
dotnet test prove
dotnet publish src/App -c Release -o consegna/programma
```

After that, on Windows, you build the installer with [Inno Setup](https://jrsoftware.org/isinfo.php) 6.7 or later. `ISCC` is its compiler, in its own folder, and `NUMBER` is the version written in `Directory.Build.props`:

```
ISCC /DVersione=NUMBER installatore\gaming-center.iss
```

The result is `consegna\GamingCenter-Setup.exe`.

## Seeing the pages in a browser

```
python prove/steam_finto.py ../fake-steam
dotnet run --project src/Banco -- ../fake-steam
```

The first command creates a fake Steam folder, with real games. The second serves the program's own pages at http://127.0.0.1:5177, with fake Windows, winget and Claude: open that address in your browser. It works on Linux too.

## What's in the folders

| Folder | What's in it |
| --- | --- |
| `src/Motore` | The engine: Steam, store, catalog, install queue, screenshots, notifications, assistant, languages. It doesn't depend on Windows |
| `src/App` | The window, and everything that's asked of Windows. The pages are in `web` |
| `src/Banco` | The same pages in a browser |
| `installatore` | The installer, with its pictures |
| `immagini` | The README's pictures |
| `licenze` | The licenses that the makers of the parts don't already put in their packages |
| `novita` | The notes of every release, in both languages |
| `prove` | The engine's tests, and `finestra.py`, which uses the real program on a real Windows |

## Adding a program

It takes one line in [`src/Motore/catalogo.json`](src/Motore/catalogo.json), in the group it belongs to:

```json
{ "id": "obs", "nome": "OBS Studio", "testo": "Dirette su Twitch e YouTube, e registrazioni.", "winget": "OBSProject.OBSStudio", "avvio": ["OBS Studio"], "cerca": "streaming diretta live registra record", "sito": "https://obsproject.com" }
```

The English for `testo` and `perdi` goes in [`src/Motore/inglese.json`](src/Motore/inglese.json), in the `catalogo` group. If `sito` or `pagina` is an Italian page, the English address goes in `indirizzi`.

| Field | What it is |
| --- | --- |
| `id` | Its name in the catalog, only lowercase letters and numbers. Always needed |
| `nome` | What it's called. Always needed |
| `testo` | What it's for, in Italian, ending with a period. Always needed |
| `sito` | Its official website. Always needed |
| `winget` | Its id on winget. Without it, the program comes from its website or the Microsoft Store |
| `avvio` | What it's called in the Start menu: needed unless there's `pagina` or `traccia`. An asterisk stands for whatever follows |
| `cerca` | Games and words that lead to it in the search, in both languages |
| `logo` | The address of its logo, published by the program's maker or by Flathub on their behalf |
| `daSolo` | `true` if it updates itself: winget would raise a false alarm, so it isn't listed among the updates |
| `pagina` | The address of a service that lives in the browser: it isn't installed, it's opened |
| `negozio` | Its code in the Microsoft Store, for what winget can't install |
| `scheda` | Only shown to people with a graphics card of this brand: `nvidia`, `amd` or `intel` |
| `guida` | A page that explains how to set it up, if installing it isn't enough |
| `perdi` | What you lose by uninstalling it, when it's more than the program itself |
| `regioni` | The packages for other regions, each with its countries: `{ "RiotGames.Valorant.KR": "KR" }` |
| `comando` | The command that winget creates, for programs with no Start menu entry |
| `file` | Where the program ends up, for the few that are neither in the Start menu nor among the commands |
| `traccia` | The file that shows it's there, for those that only serve other programs and can't be opened |
| `cartella` | Where to install it, for the few that can't choose by themselves |

## The sentences

They're written in Italian right where they're used, and `inglese.json` says how they go in English. `python prove/parole.py` finds the missing ones and the ones that are no longer needed.

## The tests on Windows

On every change to the code, GitHub builds the program, has Defender scan it and installs it the way a person would. Then it goes through every page in both languages, leaves it in the background, installs, updates and removes a program, and also tries updating Gaming Center from the previous release and uninstalling it. If only `.md` files change, it doesn't start.

From **Actions**, with **Run workflow**, you can also start them by hand:

- **Costruisci e prova** (build and test) takes the `id` of the catalog programs to install and remove;
- **Censimento dei programmi** (program census) installs the ones on winget and writes down what they're called in the Start menu, so you know what to put in `avvio`.

## Putting out a release

1. The new number goes in `Directory.Build.props`, `src/App/app.manifest` and `src/Motore/Centro.cs`: a test checks that it's the same everywhere.
2. The notes go in `novita/NUMBER.md`, in English and Italian, and the new version goes at the top of `CHANGELOG.md` and `CHANGELOG.it.md`.
3. From **Actions**, **Costruisci e prova**, press **Run workflow** with the box ticked next to "Se le prove vanno tutte bene, fa uscire questa versione" (if all the tests pass, put out this release).
