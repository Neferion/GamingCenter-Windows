#!/usr/bin/env python3
"""Tutte le frasi del programma hanno la loro in inglese?

Le cerca dove sono scritte: t`…` nelle pagine, Dico("…") e new Problema("…") nel codice, i testi del catalogo.
Poi guarda src/Motore/inglese.json: dice quelle che mancano, quelle che non servono più e quelle con i pezzi sbagliati.

    python3 prove/parole.py            controlla, e finisce con errore se qualcosa non torna
    python3 prove/parole.py elenco     le stampa tutte, file per file
"""

import json
import re
import sys
from pathlib import Path

RADICE = Path(__file__).resolve().parent.parent
MOTORE, APP = RADICE / "src/Motore", RADICE / "src/App"


def chiusa(testo, i, fine, dentro):
    """Dove finisce il pezzo che comincia a i. dentro dice cosa saltare: le stringhe e le graffe annidate."""
    while testo[i] != fine:
        i = dentro(testo, i)
    return i


# --- Le pagine: t`Scarico ${a} di ${b} MB` ---------------------------------------------------------------

def salta_js(testo, i, trovate):
    """Un passo avanti nel codice, saltando commenti e stringhe intere."""
    if testo.startswith("//", i):
        return testo.index("\n", i)
    if testo.startswith("/*", i):
        return testo.index("*/", i) + 2
    if testo[i] in "\"'":
        fine = i + 1
        while testo[fine] != testo[i]:
            fine += 2 if testo[fine] == "\\" else 1
        return fine + 1
    if testo[i] == "`":
        return modello_js(testo, i, trovate)
    if testo[i] == "/" and re.search(r"[(,=:\[!&|?{;]\s*$", testo[max(0, i - 20):i]):
        # Un'espressione regolare: può contenere virgolette
        return i + re.match(r"/(?:\\.|\[(?:\\.|[^\]])*\]|[^/\\\n])+/\w*", testo[i:]).end()
    if testo[i] == "{":
        i += 1
        while testo[i] != "}":
            i = salta_js(testo, i, trovate)
        return i + 1
    return i + 1


def modello_js(testo, inizio, trovate):
    frase, buchi, i = "", 0, inizio + 1
    while testo[i] != "`":
        if testo.startswith("${", i):
            i = salta_js(testo, i + 1, trovate)
            frase += f"{{{buchi}}}"
            buchi += 1
        elif testo[i] == "\\":
            frase += testo[i + 1]
            i += 2
        else:
            frase += testo[i]
            i += 1
    if re.search(r"(?<![\w$.])t$", testo[max(0, inizio - 3):inizio]):
        trovate.append(frase)
    return i + 1


def delle_pagine(testo):
    trovate, i = [], 0
    while i < len(testo):
        i = salta_js(testo, i, trovate)
    return trovate


def della_pagina_ferma(testo):
    """index.html: quello che è segnato con data-t."""
    for tag, seguito in re.findall(r"<(\w+[^>]* data-t[^>]*)>([^<]*)", testo):
        yield from re.findall(r'(?:aria-label|title)="([^"]+)"', tag)
        if seguito.strip():
            yield seguito.strip()


# --- Il codice: Dico("…"), Dico($"…"), new Problema("…") ----------------------------------------------------------

def stringa_cs(testo, i):
    """Legge una stringa, anche con dentro dei pezzi. Dà la frase e dove finisce."""
    pezzi = testo[i] == "$"
    i += 2 if pezzi else 1
    frase, buchi = "", 0
    while testo[i] != '"':
        if testo[i] == "\\":
            frase += {"n": "\n", '"': '"', "\\": "\\"}[testo[i + 1]]
            i += 2
        elif pezzi and testo[i] == "{" and testo[i + 1] != "{":
            fondo = 1
            i += 1
            while fondo:
                if testo[i] == '"' or testo.startswith('$"', i):
                    i = stringa_cs(testo, i)[1]
                    continue
                fondo += {"{": 1, "}": -1}.get(testo[i], 0)
                i += 1
            frase += f"{{{buchi}}}"
            buchi += 1
        else:
            frase += testo[i]
            i += 1
    return frase, i + 1


def del_codice(testo, costanti):
    for chiamata in re.finditer(r"(?<![\w.])(?:Lingua\.)?(?:Dico|new Problema)\(\s*", testo):
        i = chiamata.end()
        if testo[i] == '"' or testo.startswith('$"', i):
            yield stringa_cs(testo, i)[0]
        elif (nome := re.match(r"(?:\w+\.)*(\w+)\)", testo[i:])) and nome[1] in costanti:
            yield costanti[nome[1]]


# --- Il catalogo ------------------------------------------------------------------------------------------------------

def del_catalogo(contenuto):
    for sezione in contenuto["sezioni"]:
        yield from (sezione["titolo"], sezione["testo"])
        for gruppo in sezione["gruppi"]:
            yield gruppo["titolo"]
            if "testo" in gruppo:
                yield gruppo["testo"]
            for programma in gruppo["programmi"]:
                yield programma["testo"]
                if "perdi" in programma:
                    yield programma["perdi"]


def raccogli():
    codice = {f: f.read_text(encoding="utf-8") for cartella in (MOTORE, APP) for f in sorted(cartella.glob("*.cs"))}
    costanti = dict(re.findall(r'const string (\w+) = "((?!https?:)[^"\\]+)";', "\n".join(codice.values())))
    frasi = {}
    for f in sorted((APP / "web").glob("*.js")):
        frasi[f.name] = delle_pagine(f.read_text(encoding="utf-8"))
    frasi["index.html"] = list(della_pagina_ferma((APP / "web/index.html").read_text(encoding="utf-8")))
    for f, testo in codice.items():
        frasi[f.name] = list(del_codice(testo, costanti))
    # Le vetrine del negozio si traducono solo quando si mostrano
    frasi["Negozio.cs"] += [f for due in re.findall(r'\("([^"]+)", "([^"]+)", \w+\),', codice[MOTORE / "Negozio.cs"]) for f in due]
    frasi["catalogo.json"] = list(del_catalogo(json.loads((MOTORE / "catalogo.json").read_text(encoding="utf-8"))))
    return {nome: list(dict.fromkeys(elenco)) for nome, elenco in frasi.items() if elenco}


def main():
    frasi = raccogli()
    if sys.argv[1:] == ["elenco"]:
        for nome, elenco in frasi.items():
            print(f"\n## {nome}")
            print("\n".join(json.dumps(f, ensure_ascii=False) for f in elenco))
        return 0
    gruppi = json.loads((MOTORE / "inglese.json").read_text(encoding="utf-8"))
    parole = {italiano: inglese for gruppo in gruppi.values() for italiano, inglese in gruppo.items()}
    usate = {f for elenco in frasi.values() for f in elenco}
    indirizzi = gruppi["indirizzi"]
    guai = [f"manca in inglese ({nome}): {f}" for nome, elenco in frasi.items() for f in elenco if f not in parole]
    guai += [f"non serve più: {f}" for f in parole if f not in usate and f not in indirizzi]
    buchi = lambda frase: sorted(re.findall(r"\{\d\}", frase))
    guai += [f"pezzi diversi: {a} / {b}" for a, b in parole.items() if buchi(a) != buchi(b)]
    if sum(map(len, gruppi.values())) != len(parole):
        guai.append("una frase è scritta due volte in inglese.json")
    print("\n".join(guai) or f"{len(usate)} frasi, tutte anche in inglese.")
    return 1 if guai else 0


if __name__ == "__main__":
    sys.exit(main())
