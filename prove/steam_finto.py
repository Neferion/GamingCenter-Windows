#!/usr/bin/env python3
"""Crea una cartella di Steam finta con giochi veri, per provare il Gaming Center senza Steam.

    python3 prove/steam_finto.py CARTELLA
"""
import os
import struct
import sys
import time
import zlib
from pathlib import Path

ORA = int(time.time())
GIORNO = 86400
PROGRAMMATO = ORA + 4 * GIORNO

# numero, nome, cartella, stato, GB, minuti giocati, giorni dall'ultima volta, altro
INSTALLATI = [
    (39210, "FINAL FANTASY XIV Online", 4, 118, 214380, 0.3, ""),
    (1086940, "Baldur's Gate 3", 4, 146, 7320, 1, ""),
    (1091500, "Cyberpunk 2077", 6, 92, 5460, 3, '"buildid" "19430000"\n\t"TargetBuildID" "19440000"\n\t"BytesToDownload" "2147483648"\n\t"BytesDownloaded" "0"'),
    (1245620, "ELDEN RING", 4, 61, 8940, 9, ""),
    (1286830, "STAR WARS™: The Old Republic™", 4, 74, 38220, 12, ""),
    (2694490, "Path of Exile 2", 1026, 98, 0, 0, '"BytesToDownload" "104857600000"\n\t"BytesDownloaded" "39845888000"'),
    # Lasciato a metà dallo Steam di un Linux che usa lo stesso disco: qui è installato e non ha niente da scaricare
    (413150, "Stardew Valley", 1030, 1, 4080, 40, '"buildid" "21210000"\n\t"TargetBuildID" "21210000"\n\t"BytesToDownload" "0"\n\t"BytesDownloaded" "0"'),
    (1174180, "Red Dead Redemption 2", 4, 121, 3300, 75, ""),
    (311290, "SpellForce 3 Reforced", 4, 48, 2520, 26, '"SharedDepots"\n\t{\n\t\t"1416261" "1416260"\n\t}'),
    # Gli presta i file e basta: per Steam non è installato, anche se ha una scheda con il segno dell'aggiornamento
    (1416260, "SpellForce 3 Versus Edition", 70, 0, 2520, 26, '"LastOwner" "0"\n\t"InstalledDepots"\n\t{\n\t\t"1416261" { "manifest" "1" "size" "1" }\n\t}'),
    # Steam gli ha dato un'ora: nella sua pagina sta fra i «Programmati», non in coda
    (1142710, "Total War: WARHAMMER III", 1030, 119, 9300, 2,
     f'"buildid" "21210000"\n\t"TargetBuildID" "21330000"\n\t"BytesToDownload" "0"\n\t"BytesDownloaded" "0"\n\t"ScheduledAutoUpdate" "{PROGRAMMATO}"'),
    # Anche questi li mette Linux, per far girare i giochi di Windows
    (1493710, "Proton Experimental", 1538, 0, 0, 0, '"BytesToDownload" "0"\n\t"BytesDownloaded" "0"'),
    (4183110, "Steam Linux Runtime 4.0", 1538, 0, 0, 0, '"BytesToDownload" "0"\n\t"BytesDownloaded" "0"'),
    (228980, "Steamworks Common Redistributables", 4, 1, 0, 0, ""),
]
# giocati ma non più installati
PASSATI = {292030: (9600, 200), 620: (1260, 900), 1145360: (3540, 320), 367520: (2280, 410), 489830: (15300, 260), 105600: (6120, 700),
           632360: (2700, 510), 1151640: (4200, 610), 814380: (3900, 830), 1888930: (1980, 390), 1593500: (2460, 480), 990080: (2820, 560)}


def scrivi(file, testo):
    file.parent.mkdir(parents=True, exist_ok=True)
    file.write_text(testo, encoding="utf-8")


def scatta(file, giorni, tinta, larga=1280, alta=720):
    """Uno screenshot finto ma leggibile: un tramonto del colore che si vuole, fatto giorni fa."""
    righe = b"".join(b"\0" + bytes(int(c * (1 - y / alta * .8)) for c in tinta) * larga for y in range(alta))
    pezzo = lambda nome, dati: struct.pack(">I", len(dati)) + nome + dati + struct.pack(">I", zlib.crc32(nome + dati))
    file.parent.mkdir(parents=True, exist_ok=True)
    file.write_bytes(b"\x89PNG\r\n\x1a\n" + pezzo(b"IHDR", struct.pack(">IIBBBBB", larga, alta, 8, 2, 0, 0, 0)) + pezzo(b"IDAT", zlib.compress(righe, 6)) + pezzo(b"IEND", b""))
    os.utime(file, (ORA - giorni * GIORNO,) * 2)


def main(radice):
    radice = Path(radice)
    scrivi(radice / "steamapps/libraryfolders.vdf", '"libraryfolders"\n{\n%s}\n' % "".join(
        '\t"%d"\n\t{\n\t\t"path"\t\t"%s"\n\t}\n' % (i, str(dove).replace("\\", "\\\\")) for i, dove in enumerate((radice, radice / "altra libreria"))))
    # Una copia dimenticata in un'altra libreria: Steam tiene quella della prima, e questa resta vecchia per sempre
    scrivi(radice / "altra libreria/steamapps/appmanifest_1245620.acf",
           '"AppState"\n{\n\t"appid"\t\t"1245620"\n\t"name"\t\t"ELDEN RING"\n\t"StateFlags"\t\t"6"\n\t"installdir"\t\t"1245620"\n\t"buildid" "1"\n\t"TargetBuildID" "2"\n}\n')
    scrivi(radice / "config/loginusers.vdf",
           '"users"\n{\n\t"76561197960265732"\n\t{\n\t\t"AccountName"\t\t"prova"\n\t\t"PersonaName"\t\t"Neferion"\n\t\t"MostRecent"\t\t"1"\n\t}\n}\n')
    giochi = ""
    for numero, nome, stato, giga, minuti, giorni, altro in INSTALLATI:
        ultima = int(ORA - giorni * GIORNO) if minuti else 0
        scrivi(radice / f"steamapps/appmanifest_{numero}.acf",
               f'"AppState"\n{{\n\t"appid"\t\t"{numero}"\n\t"name"\t\t"{nome}"\n\t"StateFlags"\t\t"{stato}"\n\t"installdir"\t\t"{numero}"\n'
               f'\t"SizeOnDisk"\t\t"{giga * 10**9}"\n\t"LastPlayed"\t\t"{ultima}"\n\t{altro}\n}}\n')
        (radice / f"steamapps/common/{numero}").mkdir(parents=True, exist_ok=True)
        if minuti:
            giochi += f'"{numero}" {{ "LastPlayed" "{ultima}" "Playtime" "{minuti}" }}\n'
    for numero, (minuti, giorni) in PASSATI.items():
        giochi += f'"{numero}" {{ "LastPlayed" "{ORA - giorni * GIORNO}" "Playtime" "{minuti}" }}\n'
    for i in range(7):
        scatta(radice / f"userdata/4/760/remote/1091500/screenshots/2026120{i + 1}200000_1.png", 2 + i * 8, (255, 90 + i * 20, 40 + i * 25))
    scatta(radice / "userdata/4/760/remote/1245620/screenshots/20261101200000_1.png", 50, (230, 200, 90))
    scrivi(radice / "userdata/4/config/localconfig.vdf",
           '"UserLocalConfigStore" { "Software" { "Valve" { "Steam" { "apps" {\n' + giochi + "} } } } }\n")


if __name__ == "__main__":
    main(sys.argv[1])
