# Cosa è cambiato

[English](CHANGELOG.md)

Tutte le versioni di Gaming Center, dalla più nuova alla prima. Dalla 1.0 in poi si scaricano da [questa pagina](https://github.com/Neferion/GamingCenter-Windows/releases): quelle di prima erano prototipi, quando il progetto non era ancora pubblico.

Fatto da Neferion & Claude AI.

## 1.0.6 (30 dicembre 2026)

- **Corretto**: un aggiornamento che Steam aveva programmato per un altro giorno risultava «in coda», mentre nella coda di Steam non c'era niente. Adesso la pagina Aggiornamenti divide i giochi come la pagina Download di Steam: cosa scarica, cosa è in pausa, cosa è in coda, cosa è programmato e per quando, e cosa non è programmato.
- **Corretto**: se di un gioco era rimasta una vecchia copia in un'altra libreria di Steam, il Gaming Center poteva guardare quella, e segnalare un aggiornamento che non esisteva. Adesso guarda quella che usa Steam.
- Se in Steam hai scelto di aggiornare un gioco solo quando lo avvii, c'è scritto.

## 1.0.5 (30 dicembre 2026)

- **Corretto**: fra gli aggiornamenti dei giochi restavano cose vecchie. Un download interrotto risultava «In download» anche a Steam chiuso, e quel gioco da qui non si poteva avviare. Adesso, con Steam aperto, si vede quello che sta facendo in quel momento: cosa scarica, cosa è in coda e cosa è in pausa. Con Steam chiuso c'è scritto, insieme a quello che gli resta da fare.
- **Corretto**: se lo stesso disco lo usa anche Steam su Linux, fra i giochi comparivano Proton e Steam Linux Runtime, che su Windows non servono.
- Mentre un gioco si scarica vedi quanto pesa. La percentuale c'è solo quando il download è in pausa: finché scarica Steam non la scrive sul disco, e quella che si vedeva prima restava ferma.
- **Controlla adesso** rilegge anche i giochi.

## 1.0.4 (29 dicembre 2026)

- **Corretto**: fra gli aggiornamenti poteva comparire un gioco che non aveva niente da aggiornare. È successo con SpellForce 3 Versus Edition. Certi giochi prestano soltanto dei file a un altro: Steam ne tiene una scheda, ma non li conta fra quelli installati. Adesso fa così anche il Gaming Center.
- Un gioco risulta da aggiornare solo se Steam ha davvero qualcosa da scaricare, e il diario dice perché.
- Nelle Impostazioni, accanto al numero della versione, **Novità** apre questo elenco.

## 1.0.3 (29 dicembre 2026)

- Dove si mette la chiave di Claude c'è scritto tutto quello che va ad Anthropic, anche il tuo Paese e com'è fatto il PC. Era già così, ma non era scritto.
- La documentazione è stata ricontrollata sul programma e corretta, nelle due lingue, con una guida per compilarlo e per aggiungere un programma.
- Il trailer si ferma e riparte appena spegni o accendi le animazioni in Windows.
- L'installatore dice chi l'ha fatto.

## 1.0.2 (28 dicembre 2026)

- **Corretto**: con il programma in inglese, nelle Impostazioni la riga della lingua era rimasta in italiano.
- Ci sono anche le correzioni della 1.0.1.

## 1.0.1 (28 dicembre 2026)

Non è mai stata pubblicata: le sue correzioni sono uscite con la 1.0.2.

- **Corretto**: nella finestra piccola i nomi del menu erano tagliati.
- **Corretto**: quando chiudevi il programma, il diario segnava errori che non lo erano.

## 1.0 (28 dicembre 2026)

La prima versione pubblica.

- In italiano e in inglese: il programma, le notifiche e l'installatore. La lingua è quella di Windows, e si cambia dalle Impostazioni.
- Negli Strumenti arrivano DLSS Swapper, DLSS Updater, DLSS 5 Swapper e PowerToys. In tutto le voci sono 76.
- Ti avvisa quando esce una sua versione nuova.
- Le frasi in italiano sono state rilette e migliorate.
- Il codice è pubblico, con licenza Apache 2.0.

## 0.3 (28 dicembre 2026)

- Ha un programma di installazione, che non chiede diritti di amministratore, e si toglie dalle Impostazioni di Windows. Prima era un file solo da aprire.
- Dà meno motivi di sospetto agli antivirus: niente file che si scompattano di nascosto, e ogni versione viene esaminata da Microsoft Defender.
- **Driver della scheda video**: quello che hai, l'ultimo pubblicato da NVIDIA o AMD, e dove prenderlo.
- Nasce la sezione **Mod e addon**, con gli strumenti per FINAL FANTASY XIV (Advanced Combat Tracker, GShade), World of Warcraft (CurseForge, WowUp) e Aion 2 (PURPLE, Npcap, LOXIN, A2Tools, AION2 Hub), più Vortex.
- Negli Strumenti arrivano SCSKiller, Proton VPN, NordVPN, Bitdefender VPN ed ExitLag, e fra gli assistenti IA c'è Copilot. In tutto le voci sono 72.
- Insieme a un programma si installa quello che gli serve per funzionare, come .NET.
- Se un programma può costarti l'account di un gioco, c'è scritto.
- Se la rete inciampa, il trailer riprova invece di sparire.

## 0.2 (27 dicembre 2026)

- **Corretto**: i programmi non si installavano, perché winget rispondeva con l'errore 0x80073D54. Adesso il suo motore è dentro il programma.
- **Background**: quando riduci o chiudi la finestra, ti chiede se restare vicino all'orologio. Da lì le installazioni vanno avanti e i giochi partono dal menu dell'icona.
- **Notifiche di Windows** quando finisce un'installazione, o quando un programma ha una versione nuova.
- **Screenshot**: un album per gioco, con quelli di Steam, della NVIDIA App, di AMD, di Xbox Game Bar, dei giochi che hanno un tasto loro e delle cartelle che aggiungi tu. Anche in HDR.

## 0.1 (27 dicembre 2026)

La primissima versione.

- **I tuoi giochi** di Steam, con copertine, tempo di gioco e spazio occupato: li avvii, li installi e li togli da qui. Dietro a quello scelto parte il trailer, con l'audio se lo vuoi.
- **Scopri**: i più giocati, i più venduti, le offerte e le novità di Steam, con prezzi, recensioni, foto e trailer.
- **Negozi, strumenti, emulatori e cloud gaming**: 55 voci. Quelle su winget si installano, si aggiornano e si disinstallano da qui, le altre portano al sito ufficiale.
- **Claude** dentro la finestra, che vede i giochi e i programmi del PC e ti propone i pulsanti da premere, più le app di Claude, ChatGPT e Gemini.
- Si usa anche con la tastiera e con il controller, e la ricerca si apre con `Ctrl K`.
