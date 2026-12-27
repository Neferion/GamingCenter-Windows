"""Apre il programma in condizioni diverse e guarda cosa risponde winget: da amministratore e da persona, con e senza il file winmd vicino.

    python prove/condizioni.py CARTELLA_DEL_PROGRAMMA [IL FILE WINMD]
"""
import os
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

from persona import Persona

QUI = Path(__file__).parent
CARTELLA, WINMD = Path(sys.argv[1]).resolve(), Path(sys.argv[2]) if len(sys.argv) > 2 else None
base = Path(tempfile.mkdtemp(prefix="gc-condizioni-"))


def apri(persona, comando, ambiente=None):
    return Persona(comando, ambiente) if persona else subprocess.Popen(comando, env=ambiente)


for persona in (False, True):
    chi = "persona" if persona else "amministratore"
    foglio = base / f"sonda-{chi}.txt"
    apri(persona, [sys.executable, str(QUI / "sonda.py"), str(foglio)]).wait(120)
    print(f"\n== Sonda da {chi}\n" + (foglio.read_text(encoding="utf-8") if foglio.exists() else "niente"), flush=True)

for winmd in (False, True) if WINMD else (False,):
    for persona in (False, True):
        chi = f"{'persona' if persona else 'amministratore'}{', con il winmd vicino' if winmd else ''}"
        casa = base / chi.replace(" ", "-").replace(",", "")
        shutil.copytree(CARTELLA, casa / "programma")
        if winmd:
            shutil.copy(WINMD, casa / "programma")
        ambiente = dict(os.environ, GC_CARTELLA=str(casa / "dati"))
        inizio = time.time()
        aperto = apri(persona, [str(casa / "programma" / "GamingCenter.exe")], ambiente)
        diario = casa / "dati" / "diario.txt"
        leggi = lambda: diario.read_text(encoding="utf-8") if diario.exists() else ""
        while time.time() - inizio < 150 and not any(f"  {c}" in leggi() for c in ("programmi ", "winget ")) and aperto.poll() is None:
            time.sleep(1)
        time.sleep(2)
        print(f"\n== Programma da {chi}: {time.time() - inizio:.0f} secondi, {'aperto' if aperto.poll() is None else 'si è chiuso da solo'}\n{leggi()}", flush=True)
        aperto.kill()
        time.sleep(2)
