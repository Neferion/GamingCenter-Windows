# Gaming Center for Windows

[Italiano](README.it.md)

Your games, the programs you need to play and AI assistants, all in one window. In English and Italian.

Made by Neferion & Claude AI. It's the sibling of the Gaming Center in [NeferOS](https://github.com/Neferion/neferos).

**[Download Gaming Center](https://github.com/Neferion/GamingCenter-Windows/releases/latest)** (Windows 10 or 11, 64-bit)

[Changelog](CHANGELOG.md): what changed in every version.

![The Tools page, with programs to install, update and open](immagini/tools.png)

## What it does

- **Your games**: the ones from Steam, with covers, play time and disk space. You start, install and remove them from here, and the trailer plays behind the selected one, if animations are on in Windows. With Steam open, you also see what it's downloading.
- **Screenshots**: one album per game. It finds them where Steam, the NVIDIA App, AMD, Xbox Game Bar and games with their own key save them, plus any folder you add. HDR ones (`.jxr`) show with the right light.
- **Discover**: the most played games, the best sellers in your country, sales and upcoming releases on Steam, with prices, reviews, images and trailers.
- **Stores, mods and add-ons, tools, emulators and cloud gaming**: more than 70 entries. The ones on winget install from here, along with whatever they need to run, such as .NET, and you update and uninstall them from here too. The others take you to their official website or the Microsoft Store. If a program can cost you a game account, it says so.
- **Graphics driver**: the one you have, the latest that NVIDIA or AMD published for your card, and where to get it.
- **AI assistants**: Claude inside the window, which can see your games and programs and suggests buttons for you to press, plus the Claude, ChatGPT, Gemini and Copilot apps.
- **Background**: when you minimize or close the window, it asks whether to stay near the clock. From there installs keep going, games start from the icon's menu, and Windows tells you when something finishes or a new version is out.
- **Keyboard and controller**: arrows or stick to move, A to confirm, B to go back, LB and RB to change section, Y to search. On the keyboard, `Ctrl K` opens search.

It doesn't show Epic, GOG or Xbox libraries yet, and it doesn't tune Windows for gaming.

## Installing it

Open `GamingCenter-Setup.exe`. It installs just for you, in `%LOCALAPPDATA%\Programs\Gaming Center`, without administrator rights. To update it, open the new installer: your settings stay. To remove it, go to Windows Settings, under **Installed apps** (**Apps & features** on Windows 10).

You need Windows 11, or Windows 10 version 2004 or later. You don't need winget, because its engine comes with the program. WebView2 is usually there already: if it isn't, the program tells you and opens the Microsoft page to get it from. Tests run on Windows Server 2025, which shares its core with Windows 11 24H2. It hasn't been tested on Windows 10 yet.

It starts in Italian if Windows is in Italian, and in English otherwise. You can switch in **Settings**.

If something goes wrong, [open an issue](https://github.com/Neferion/GamingCenter-Windows/issues) and attach the log, `diario.txt`: in **Settings**, under **Log**, press **Open folder**. It's written in Italian. Have a look at it first: it can contain names of folders on your PC and of games you have.

### The Windows warning

The program isn't signed, and few people have downloaded it so far. That's why your browser may say the file isn't commonly downloaded, and Windows may stop it with "Windows protected your PC". If you downloaded it from this page, choose **More info**, then **Run anyway**. The warning goes away on its own once many people have installed that version, and starts over with the next one.

You can check what you downloaded: on the release page, GitHub shows the SHA-256 next to every file. PowerShell works out yours, with `Get-FileHash GamingCenter-Setup.exe` in the folder it's in: apart from upper and lower case, the two have to match. GitHub builds every release itself, from the code you see here.

There's nothing hidden inside:

- the parts from .NET, WebView2 and winget are whole files, with Microsoft's signature. Only our three files are unsigned;
- the program doesn't secretly unpack anything else, doesn't ask for administrator rights and doesn't start with Windows. If a program you install from here needs those rights, its own installer asks for them.

Every time GitHub builds the program, [`prove/antivirus.ps1`](prove/antivirus.ps1) checks the signatures and has Microsoft Defender scan the installer and the program with that day's definitions.

## What leaves your PC

- **Steam** gets the numbers of the games it has to send images, trailers, prices and news for, what you type in the search, your language and your country. Your Steam password is never needed here.
- **Winget** talks to Microsoft's servers and to the programs' publishers, just like from the command line. If you install a program from here you accept its license terms, like with `winget install --accept-package-agreements`.
- **NVIDIA or AMD**, depending on your graphics card, can see which model you want the latest driver for. NVIDIA is also told whether you have Windows 10 or 11.
- **GitHub** says whether a new version of Gaming Center is out. The program just tells you: it doesn't download or install it by itself.
- **Anthropic** only comes in if you add an API key and ask Claude something. It gets your question, your country and what your PC is like: processor, graphics card, driver, memory and Windows version. If they're needed for the answer, it also gets the list of your games, with how much and when you played them, and which programs from the catalog you have.
- **Program logos** come from their makers' websites, GitHub or Flathub, and are downloaded again once a month at most.

The program collects no statistics. WebView2, the Edge engine that draws the window, may talk to Microsoft on its own.

Settings, game data, logos, thumbnails, the API key and the log are in `%LOCALAPPDATA%\GamingCenter`. The key goes only to Anthropic, and it's encrypted for your Windows user: copied elsewhere, it can't be read. Your screenshots are only read: the program doesn't move them, change them or send them to anyone.

## Working on it

How to build it, how to add a program and where the English sentences are is all in [CONTRIBUTING.md](CONTRIBUTING.md).

## Licenses

The code is under the [Apache 2.0](LICENSE) license. Anyone who redistributes it, even modified, has to include what's written in [NOTICE](NOTICE), which says who made it. The icons, the background and the installer's pictures are by Neferion & Claude AI, under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).

The program includes [.NET](https://github.com/dotnet/runtime) and [winget](https://github.com/microsoft/winget-cli) (MIT), the two files that connect .NET to Windows ([Windows SDK license](https://learn.microsoft.com/legal/windows-sdk/license)), [WebView2](https://learn.microsoft.com/microsoft-edge/webview2/) (BSD), [hls.js](https://github.com/video-dev/hls.js) (Apache 2.0), [Inter](https://rsms.me/inter/) and a reduced version of Federo, renamed as its license asks (OFL). Their licenses are installed with the program, in the `licenses` folder.

Game images, trailers and prices come from Steam and belong to whoever made them: the program shows them, it doesn't contain them. Gaming Center is an independent project, not affiliated with or endorsed by Valve, Microsoft, NVIDIA, AMD, Anthropic or the makers of the programs it lists. Names and logos belong to their owners.
