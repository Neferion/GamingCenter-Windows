# Gaming Center for Windows

[Italiano](README.it.md)

Your games, the programs you need to play and AI assistants, all in one window. In English and Italian.

**[Download Gaming Center](https://github.com/Neferion/GamingCenter-Windows/releases/latest)** (Windows 10 or 11, 64-bit)

![The Tools page, with programs to install, update and open](immagini/tools.png)

Made by Neferion & Claude AI. It's the sibling of the Gaming Center in [NeferOS](https://github.com/Neferion/neferos).

## What it does

- **Your games**: the ones from Steam, with covers, play time and disk space. Start, install and remove them from here, with the trailer playing behind the selected one.
- **Screenshots**: one album per game, from Steam, the NVIDIA App, AMD, Xbox Game Bar, games with their own key and any folder you add. HDR ones (`.jxr`) show with the right light.
- **Discover**: the most played, the best sellers in your country, sales and upcoming games on Steam, with prices, reviews, images and trailers.
- **Stores, mods and add-ons, tools, emulators and cloud gaming**: 76 entries. The ones on winget install, update and uninstall with one click, along with whatever they need to run, such as .NET. The others take you to their official website. Where a game's maker can punish people for using a program, it says so right there.
- **Graphics driver**: the one you have, the latest that NVIDIA or AMD published for your card, and where to get it.
- **AI assistants**: Claude inside the window, which can see your games and programs and suggests buttons for you to press, plus the Claude, ChatGPT, Gemini and Copilot apps.
- **Background**: when you minimize or close it, it asks whether to stay near the clock. From there installs keep going, games start from the icon's menu, and Windows tells you when something finishes or a program has a new version.
- **Keyboard and controller**: arrows or stick to move, A to confirm, B to go back, LB and RB to change section, Y to search. `Ctrl K` opens search.

It doesn't yet show Epic, GOG or Xbox libraries, or tune Windows for gaming.

## Installing it

Open `GamingCenter-Setup.exe`. It installs just for you, in `%LOCALAPPDATA%\Programs\Gaming Center`, without administrator rights. To update, open the new one: your settings stay. To remove it, go to Windows Settings, under **Installed apps**.

You need Windows 11, or Windows 10 version 2004 or later. You don't need winget, because its engine comes with the program, and WebView2 is usually there already. Tests run on Windows Server 2025, which shares its core with Windows 11 24H2. It hasn't been tested on Windows 10 yet.

The language follows Windows. You can switch it in **Settings**.

If something goes wrong, [open an issue](https://github.com/Neferion/GamingCenter-Windows/issues) and attach the log, which you can reach from **Settings**. Have a look at it first: it can contain names of folders on your PC.

### The Windows warning

The program isn't signed, so your browser may say the file isn't commonly downloaded, and Windows that the publisher is unknown. If you downloaded it from this page, choose **More info**, then **Run anyway**. Only a signature from a verified publisher removes that warning.

You can check what you downloaded: GitHub shows the SHA-256 of every file next to it on the release page, and every release is built by GitHub from the code you see here. [`prove/antivirus.ps1`](prove/antivirus.ps1) checks each build:

- the parts from .NET, WebView2 and winget are whole files with Microsoft's signature; only our three files are unsigned;
- nothing unpacks itself in secret, asks for administrator rights or starts with Windows;
- Microsoft Defender scans the installer and the program with that day's definitions.

## What leaves your PC

- Steam gets the numbers of the games it has to send images, trailers and prices for, your language and your country. Your Steam password is never needed here.
- Winget talks to Microsoft's servers and to the programs' publishers, just like from the command line. Installing a program from here accepts its license terms, like `winget install --accept-package-agreements`.
- NVIDIA or AMD, depending on your card, get the name of the card and of your Windows, to tell which driver is the latest.
- GitHub is asked whether a new version of Gaming Center is out. It doesn't download or install it by itself.
- Anthropic gets your questions to Claude and the lists of your games and programs, only if you add an API key and ask something.
- Program logos come once from their publishers, mostly through Flathub.

The program collects no statistics. WebView2, the Edge engine that draws the window, may talk to Microsoft on its own.

Settings, covers, thumbnails, the key and the log are in `%LOCALAPPDATA%\GamingCenter`. The key is encrypted for your Windows user: copied elsewhere, it can't be read. Your screenshots are only read, never moved, copied or sent.

## Working on it

You need the .NET 10 SDK. It builds on Linux too.

```
dotnet test prove
dotnet publish src/App -c Release -o consegna/programma
```

The installer is built on Windows with [Inno Setup](https://jrsoftware.org/isinfo.php) 6.7 or later: `ISCC /DVersione=1.0 installatore\gaming-center.iss`.

The code and its comments are in Italian.

| Folder | What's in it |
| --- | --- |
| `src/Motore` | The engine: Steam, store, catalog, install queue, screenshots, notifications, assistant, languages. It doesn't depend on Windows |
| `src/App` | The window, and everything that's asked of Windows. The pages are in `web` |
| `src/Banco` | The same pages in a browser, with fake Windows, winget and Claude: `dotnet run --project src/Banco -- STEAM_FOLDER` |
| `installatore` | The installer, with its pictures |
| `prove` | The engine's tests, and `finestra.py`, which uses the real program on a real Windows |

**Adding a program** takes one line in [`src/Motore/catalogo.json`](src/Motore/catalogo.json), with its text in Italian, and the English in [`src/Motore/inglese.json`](src/Motore/inglese.json). [`Catalogo.cs`](src/Motore/Catalogo.cs) explains each field.

```json
{ "id": "obs", "nome": "OBS Studio", "testo": "Dirette su Twitch e YouTube, e registrazioni.", "winget": "OBSProject.OBSStudio", "avvio": ["OBS Studio"], "sito": "https://obsproject.com" }
```

**Sentences** are written in Italian where they're used, and `inglese.json` says how they go in English. `python prove/parole.py` finds the missing ones.

On every push, GitHub builds the program, has Defender scan it and installs it the way a person would. It goes through every page in both languages, leaves it in the background, installs, updates and removes a program, then updates and uninstalls Gaming Center itself.

## Licenses

The code is under the [Apache 2.0](LICENSE) license. The icons, the background and the installer's pictures are by Neferion & Claude AI, under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).

The program includes [.NET](https://github.com/dotnet/runtime) and [winget](https://github.com/microsoft/winget-cli) (MIT), [WebView2](https://learn.microsoft.com/microsoft-edge/webview2/) (BSD), [hls.js](https://github.com/video-dev/hls.js) (Apache 2.0), [Inter](https://rsms.me/inter/) and a reduced version of Federo, renamed as its license asks (OFL). Their licenses are installed with it, in `licenses`.

Game images, trailers and prices come from Steam and belong to whoever made them: the program shows them, it doesn't contain them. Gaming Center is an independent project, not affiliated with or endorsed by Valve, Microsoft, NVIDIA, AMD, Anthropic or the makers of the programs it lists. Names and logos belong to their owners.
