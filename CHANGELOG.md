# What's changed

[Italiano](CHANGELOG.it.md)

Every version of Gaming Center, from the newest to the first. You can download the ones from 1.0 on from [this page](https://github.com/Neferion/GamingCenter-Windows/releases): the earlier ones were prototypes, from before the project was public.

Made by Neferion & Claude AI.

## 1.0.6 (December 30, 2026)

- **Fixed**: an update that Steam had scheduled for another day showed as "waiting", while there was nothing in Steam's queue. Now the Updates page sorts games the way Steam's Downloads page does: what's downloading, what's paused, what's queued, what's scheduled and for when, and what isn't scheduled.
- **Fixed**: if an old copy of a game was left in another Steam library, Gaming Center could look at that one, and report an update that didn't exist. Now it looks at the one Steam uses.
- If you've set a game in Steam to update only when you launch it, it says so.

## 1.0.5 (December 30, 2026)

- **Fixed**: old entries stayed among the game updates. An interrupted download still showed as "Downloading" even with Steam closed, and you couldn't start that game from here. Now, with Steam open, you see what it's doing at that moment: what's downloading, what's waiting and what's paused. When Steam is closed it says so, along with what's left to do.
- **Fixed**: if Steam on Linux uses the same drive, Proton and Steam Linux Runtime showed up among the games. They do nothing on Windows.
- While a game downloads, you see how big the download is. The percentage is there only when it's paused: Steam doesn't write it to disk while downloading, and the one you saw before never moved.
- **Check now** also looks at the games again.

## 1.0.4 (December 29, 2026)

- **Fixed**: a game with nothing to update could show up among the updates. It happened with SpellForce 3 Versus Edition. Some games only lend files to another one: Steam keeps a record of them, but doesn't count them as installed. Now Gaming Center doesn't either.
- A game is marked as having an update only when Steam really has something to download, and the log says why.
- In Settings, next to the version number, **What's new** opens this list.

## 1.0.3 (December 29, 2026)

- Where you add the Claude key, it says everything that goes to Anthropic, including your country and what your PC is like. It already worked this way, but it wasn't written down.
- The documentation has been checked against the program and corrected, in both languages, with a guide to building it and adding a program.
- The trailer stops and starts again as soon as you turn animations off or on in Windows.
- The installer says who made it.

## 1.0.2 (December 28, 2026)

- **Fixed**: with the program in English, the language row in Settings was still in Italian.
- It also has the fixes from 1.0.1.

## 1.0.1 (December 28, 2026)

It was never published: its fixes came out with 1.0.2.

- **Fixed**: in small windows, the names in the menu were cut.
- **Fixed**: when you closed the program, the log recorded errors that weren't errors.

## 1.0 (December 28, 2026)

The first public version.

- In English and Italian: the program, the notifications and the installer. The language follows Windows, and you can switch it in Settings.
- New in Tools: DLSS Swapper, DLSS Updater, DLSS 5 Swapper and PowerToys. That makes 76 entries in all.
- It tells you when a new version of itself is out.
- The Italian text has been reread and improved.
- The code is public, under the Apache 2.0 license.

## 0.3 (December 28, 2026)

- It has an installer, which doesn't ask for administrator rights, and you remove it from Windows Settings. Before, it was a single file to open.
- It gives antivirus programs fewer reasons to be suspicious: no files that unpack themselves behind the scenes, and Microsoft Defender examines every version.
- **Graphics driver**: the one you have, the latest from NVIDIA or AMD, and where to get it.
- The new **Mods and add-ons** section has the tools for FINAL FANTASY XIV (Advanced Combat Tracker, GShade), World of Warcraft (CurseForge, WowUp) and Aion 2 (PURPLE, Npcap, LOXIN, A2Tools, AION2 Hub), plus Vortex.
- New in Tools: SCSKiller, Proton VPN, NordVPN, Bitdefender VPN and ExitLag. Copilot joins the AI assistants. That makes 72 entries in all.
- Installing a program also installs what it needs to work, such as .NET.
- If a program can cost you your account in a game, it says so.
- If the connection stumbles, the trailer tries again instead of disappearing.

## 0.2 (December 27, 2026)

- **Fixed**: programs didn't install, because winget answered with error 0x80073D54. Now its engine is inside the program.
- **Background**: when you minimize or close the window, it asks whether to stay next to the clock. From there installs keep going, and games start from the icon's menu.
- **Windows notifications** when an install finishes, or when a program has a new version.
- **Screenshots**: an album for each game, with the ones from Steam, the NVIDIA App, AMD, Xbox Game Bar, games with a screenshot key of their own, and the folders you add. In HDR too.

## 0.1 (December 27, 2026)

The very first version.

- **Your games** from Steam, with covers, play time and disk space: you start, install and remove them from here. The trailer plays behind the selected one, with sound if you want it.
- **Discover**: the most played, the best sellers, the deals and the new releases on Steam, with prices, reviews, pictures and trailers.
- **Stores, tools, emulators and cloud gaming**: 55 entries. The ones on winget install, update and uninstall from here, the others take you to their official website.
- **Claude** inside the window, which sees the games and programs on your PC and suggests buttons to press, plus the Claude, ChatGPT and Gemini apps.
- It also works with the keyboard and a controller, and `Ctrl K` opens the search.
