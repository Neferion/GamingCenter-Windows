"""Prova il programma vero su un Windows vero: lo apre, gira le pagine, muove la finestra, installa e toglie un programma.

    python prove/finestra.py GamingCenter.exe [CARTELLA DEI RISULTATI]

Si collega al motore di Edge che sta dentro la finestra, quindi preme gli stessi pulsanti che premerebbe una persona. L'exe sta da solo
in una cartella vuota e si apre senza diritti di amministratore, come quando qualcuno lo scarica e ci fa doppio clic.
"""
import ctypes
import json
import os
import shutil
import subprocess
import sys
import time
from ctypes import wintypes
from pathlib import Path

from PIL import ImageGrab
from playwright.sync_api import sync_playwright

from persona import Persona

QUI = Path(__file__).parent
CASA = Path(os.environ["TEMP"]) / f"gc-prove-{int(time.time())}"
(CASA / "Download").mkdir(parents=True)
EXE = Path(shutil.copy(sys.argv[1], CASA / "Download"))
USCITA = Path(sys.argv[2] if len(sys.argv) > 2 else "risultati").resolve()
USCITA.mkdir(parents=True, exist_ok=True)
PORTA = 9333
u32 = ctypes.windll.user32
u32.SetProcessDPIAware()
esiti = []


def segna(nome, bene, dettaglio=""):
    esiti.append((nome, bool(bene)))
    print(f"[{'ok' if bene else 'NO'}] {nome}{'  ' + str(dettaglio) if dettaglio != '' else ''}", flush=True)


def foto(nome):
    ImageGrab.grab().save(USCITA / f"{nome}.png")


def aspetta(condizione, secondi=20, passo=0.25, dillo=None):
    fine = time.time() + secondi
    guaio = None
    while time.time() < fine:
        try:
            if valore := condizione():
                return valore
        except Exception as e:
            guaio = e
        time.sleep(passo)
    if dillo:
        print(f"   {dillo}: {repr(guaio)[:700]}", flush=True)
    return None


def finestra(pid):
    trovate = []

    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def guarda(h, _):
        di = wintypes.DWORD()
        u32.GetWindowThreadProcessId(h, ctypes.byref(di))
        testo = ctypes.create_unicode_buffer(200)
        u32.GetWindowTextW(h, testo, 200)
        if di.value == pid and testo.value == "Gaming Center":
            trovate.append(h)
        return True

    u32.EnumWindows(guarda, 0)
    return trovate[0] if trovate else None


def riquadro(h):
    r = wintypes.RECT()
    u32.GetWindowRect(h, ctypes.byref(r))
    return r.left, r.top, r.right - r.left, r.bottom - r.top


def cima(h):
    """Quanto spazio resta sopra la pagina: niente da normale, e a tutto schermo la pagina comincia dove comincia lo schermo."""
    p = wintypes.POINT(0, 0)
    u32.ClientToScreen(h, ctypes.byref(p))
    return p.y if u32.IsZoomed(h) else p.y - riquadro(h)[1]


class Programma:
    """Il Gaming Center aperto, con la pagina a portata di mano."""

    def __init__(self, p, cartella, steam=None):
        ambiente = dict(os.environ, GC_CARTELLA=str(cartella), GC_EDGE=f"--remote-debugging-port={PORTA}")
        if steam:
            ambiente["GC_STEAM"] = str(steam)
        self.cartella = Path(cartella)
        self.ambiente = ambiente
        inizio = time.time()
        self.processo = Persona([str(EXE)], ambiente)
        self.h = aspetta(lambda: finestra(self.processo.pid), 60)
        self.errori = []
        self.browser, self.pagina = aspetta(lambda: self.collega(p), 60, 0.5, "non mi collego alla finestra")
        self.pagina.on("pageerror", lambda e: self.errori.append(str(e)))
        self.pagina.on("console", lambda m: self.errori.append(m.text) if m.type == "error" and "404" not in m.text else None)
        self.pagina.wait_for_selector("#voci button", timeout=30000)
        self.avvio = time.time() - inizio

    @staticmethod
    def collega(p):
        """Se ci si collega prima che la pagina sia partita Playwright non la vede: allora si stacca e riprova."""
        browser = p.chromium.connect_over_cdp(f"http://127.0.0.1:{PORTA}")
        for pagina in browser.contexts[0].pages:
            if "gamingcenter" in pagina.url:
                return browser, pagina
        browser.close()
        return None

    def vai(self, dove, attesa=1.5):
        self.pagina.evaluate("d => { location.hash = '#/' + d; }", dove)
        time.sleep(attesa)

    def chiudi(self):
        try:
            self.pagina.click("#finestra [data-cosa=chiudi]", timeout=5000)
        except Exception as e:
            print("   chiusura:", str(e)[:200])
        try:
            self.processo.wait(20)
            uscito = True
        except TimeoutError:
            self.processo.kill()
            uscito = False
        try:
            self.browser.close()
        except Exception:
            pass
        return uscito

    def diario(self):
        f = self.cartella / "diario.txt"
        return f.read_text(encoding="utf-8") if f.exists() else ""


def topo(x, y, *fasi):
    u32.SetCursorPos(int(x), int(y))
    for fase in fasi:
        u32.mouse_event({"giu": 2, "su": 4}[fase], 0, 0, 0, 0)
        time.sleep(0.08)


def acceso(gioco):
    """Steam scrive nel registro quale gioco è aperto."""
    subprocess.run(["reg", "add", r"HKCU\Software\Valve\Steam", "/v", "RunningAppID", "/t", "REG_DWORD", "/d", str(gioco), "/f"], check=True, capture_output=True)


def con_i_giochi(p):
    print("\n== Con una libreria di Steam (finta, ma con giochi veri)")
    base = Path(os.environ["RUNNER_TEMP"] if "RUNNER_TEMP" in os.environ else os.environ["TEMP"]) / "gc"
    shutil.rmtree(base, ignore_errors=True)
    subprocess.run([sys.executable, str(QUI / "steam_finto.py"), str(base / "steam")], check=True)
    gc = Programma(p, base / "dati", base / "steam")
    g = gc.pagina
    segna("si apre", gc.h and g, f"{gc.avvio:.1f} secondi")
    segna("trova i giochi", aspetta(lambda: g.locator(".fila .copertina").count() >= 8, 30), g.locator(".fila .copertina").count())
    segna("arrivano le copertine", aspetta(lambda: g.evaluate("[...document.querySelectorAll('.fila .copertina img')].filter(i => i.naturalWidth > 100).length") == 8, 30))
    segna("parte il trailer", aspetta(lambda: g.evaluate("(() => { const v = document.querySelector('.palco video'); return v && v.currentTime > 7 && v.videoWidth; })()"), 40),
          g.evaluate("(() => { const v = document.querySelector('.palco video'); return v ? `${v.videoWidth}x${v.videoHeight}, secondo ${v.currentTime.toFixed(1)}` : 'niente video'; })()"))
    time.sleep(1)
    foto("1-inizio")

    prima = riquadro(gc.h)
    cime = [cima(gc.h)]
    for _ in range(2):
        g.click("#finestra [data-cosa=riduci]")
        ridotta = aspetta(lambda: u32.IsIconic(gc.h), 5)
        u32.ShowWindow(gc.h, 9)
        aspetta(lambda: not u32.IsIconic(gc.h), 5)
        time.sleep(0.6)
    segna("si riduce e torna della stessa misura", ridotta and riquadro(gc.h) == prima, f"{prima} {riquadro(gc.h)}")
    g.click("#finestra [data-cosa=ingrandisci]")
    segna("si ingrandisce", aspetta(lambda: u32.IsZoomed(gc.h), 5), riquadro(gc.h))
    time.sleep(1)
    foto("2-ingrandita")
    cime.append(cima(gc.h))
    g.click("#finestra [data-cosa=ingrandisci]")
    aspetta(lambda: not u32.IsZoomed(gc.h), 5)
    time.sleep(0.5)
    segna("torna come prima", riquadro(gc.h) == prima, riquadro(gc.h))
    cime.append(cima(gc.h))
    x, y, larga, _ = prima
    topo(x + 330, y + 26, "giu")
    for i in range(1, 12):
        topo(x + 330 + i * 6, y + 26 + i * 3)
        time.sleep(0.03)
    topo(x + 396, y + 59, "su")
    time.sleep(0.6)
    dopo = riquadro(gc.h)
    cime.append(cima(gc.h))
    segna("sopra la pagina non resta mai una striscia vuota", cime == [0, 0, 0, 0], cime)
    segna("si trascina dalla cima", dopo[:2] != prima[:2] and dopo[2:] == prima[2:], f"{prima[:2]} -> {dopo[:2]}")

    for nome in ("giochi", "scopri", "negozi", "strumenti", "emulatori", "cloud", "ia", "aggiornamenti", "impostazioni"):
        gc.vai(nome)
    segna("il PC si descrive", "GB di RAM" in g.inner_text("main"), g.inner_text(".regole .regola:nth-child(3)").replace("\n", " / "))
    foto("3-impostazioni")
    gc.vai("gioco/1091500", 4)
    segna("scheda di un gioco", g.locator(".media button").count() == 9 and "CD PROJEKT" in g.inner_text(".fatti"))
    foto("4-scheda")
    g.click(".media button >> nth=1")
    segna("trailer a tutta finestra", aspetta(lambda: g.evaluate("(() => { const v = document.querySelector('#cinema video'); return v && v.currentTime > 1; })()"), 25))
    foto("5-cinema")
    g.keyboard.press("Escape")

    # Claude: con una chiave inventata, ma con il server vero e la cifratura vera di Windows
    finta = "sk-ant-prova-non-valida"
    gc.vai("ia")
    g.fill(".claude input", finta)
    g.click(".claude button.oro")
    segna("Anthropic risponde, e non accetta una chiave inventata", aspetta(lambda: "non riconosce questa chiave" in g.inner_text("#avvisi"), 20), g.inner_text("#avvisi").replace("\n", " "))
    subprocess.run(["powershell", "-c", "Add-Type -AssemblyName System.Security; [IO.File]::WriteAllBytes('" + str(gc.cartella / "chiave.bin")
                    + "', [Security.Cryptography.ProtectedData]::Protect([Text.Encoding]::UTF8.GetBytes('" + finta + "'), $null, 'CurrentUser'))"], check=True)
    gc.vai("impostazioni")
    gc.vai("ia")
    g.fill(".claude textarea", "Ciao")
    g.press(".claude textarea", "Enter")
    segna("legge la chiave cifrata da Windows e la usa", aspetta(lambda: "non riconosce questa chiave" in g.inner_text(".claude"), 20), g.inner_text(".claude").replace("\n", " ")[:200])
    foto("6-claude")
    (gc.cartella / "chiave.bin").unlink()

    # Un gioco che parte: la finestra si fa da parte, e poi torna
    acceso(1091500)
    fatta = aspetta(lambda: u32.IsIconic(gc.h), 12)
    acceso(0)
    segna("si fa da parte quando parte un gioco, e poi torna", fatta and aspetta(lambda: not u32.IsIconic(gc.h), 25))

    # A tutto schermo: torna grande dopo un gioco, e anche quando si apre il programma una seconda volta
    g.click("#finestra [data-cosa=ingrandisci]")
    aspetta(lambda: u32.IsZoomed(gc.h), 5)
    acceso(1091500)
    fatta = aspetta(lambda: u32.IsIconic(gc.h), 12)
    acceso(0)
    aspetta(lambda: not u32.IsIconic(gc.h), 25)
    time.sleep(1)
    segna("se era a tutto schermo, dopo il gioco torna a tutto schermo", fatta and u32.IsZoomed(gc.h), riquadro(gc.h))
    g.click("#finestra [data-cosa=riduci]")
    aspetta(lambda: u32.IsIconic(gc.h), 5)
    secondo = Persona([str(EXE)], gc.ambiente)
    aspetta(lambda: not u32.IsIconic(gc.h), 15)
    time.sleep(1)
    segna("aprirlo due volte riporta avanti la prima finestra", secondo.poll() == 0 and u32.IsZoomed(gc.h) and u32.GetForegroundWindow() == gc.h)
    g.mouse.click(700, 20)
    segna("con il controller il bordo si vede anche dopo il mouse", g.evaluate(
        "(() => { const b = document.querySelector('.voci button'); b.focus({ focusVisible: true }); return b.matches(':focus-visible'); })()"))
    segna("nessun errore nella pagina", not gc.errori, gc.errori[:3])
    segna("si chiude", gc.chiudi())

    # Riaperto, si ricorda che era a tutto schermo e quanto era grande prima
    gc = Programma(p, base / "dati", base / "steam")
    time.sleep(1)
    grande = bool(u32.IsZoomed(gc.h)), cima(gc.h)
    gc.pagina.click("#finestra [data-cosa=ingrandisci]")
    aspetta(lambda: not u32.IsZoomed(gc.h), 5)
    time.sleep(1)
    segna("riaperto, torna com'era", grande == (True, 0) and riquadro(gc.h) == dopo and cima(gc.h) == 0, f"{grande} {riquadro(gc.h)} {cima(gc.h)}, {gc.avvio:.1f} secondi")
    segna("si richiude", gc.chiudi())
    return gc


def programmi(p, quale, numero="", vecchia=""):
    print(f"\n== Un PC senza Steam, e winget al lavoro su «{quale}»")
    base = CASA / "gc-nuovo"
    shutil.rmtree(base, ignore_errors=True)
    subprocess.run(["reg", "delete", r"HKCU\Software\Valve", "/f"], capture_output=True)
    if vecchia:
        # Una versione di prima, messa dal prompt: così c'è qualcosa da aggiornare
        fatto = subprocess.run(["winget", "install", "--id", numero, "--version", vecchia, "--exact", "--silent", "--accept-package-agreements", "--accept-source-agreements"], capture_output=True)
        print(f"   {numero} {vecchia} dal prompt: codice {fatto.returncode}")
    gc = Programma(p, base)
    g = gc.pagina
    leggi = "id => import('./stato.js').then(m => { const p = m.stato.programmi.get(id); return { ...p, controllato: m.stato.controllato, guaio: m.stato.guaio }; })"
    stato = lambda: g.evaluate(leggi, quale)
    nome = g.evaluate("id => import('./stato.js').then(m => m.vociCatalogo().find(p => p.id === id).nome)", quale)
    casa = next(z for z in ("negozi", "strumenti", "emulatori", "cloud", "ia") if g.evaluate(
        "([z, id]) => import('./stato.js').then(m => m.vociCatalogo().some(p => p.id === id && p.sezione === z))", [z, quale]))
    riga = g.locator(".programma", has=g.locator(".nome", has_text=nome)).first

    segna("accoglie chi non ha Steam", aspetta(lambda: "Cosa giochi oggi?" in g.inner_text(".palco"), 15))
    time.sleep(3)
    foto("7-senza-steam")
    s = aspetta(lambda: (x := stato())["controllato"] and x, 180, 0.5)
    segna("winget risponde", s and not s["guaio"], s)

    if vecchia:
        segna("vede la versione vecchia", s and s["presenza"] == "daAggiornare" and s["versione"].startswith(vecchia[:3]), f"{s.get('versione')} -> {s.get('ultima')}")
        gc.vai("aggiornamenti")
        foto("8-da-aggiornare")
        riga.locator("button", has_text="Aggiorna").first.click()
        time.sleep(1)
        aspetta(lambda: fermo(stato), 420, 1)
        fatto = aspetta(lambda: (x := stato())["presenza"] == "presente" and x.get("versione") != s["versione"] and x, 40, 1)
        segna("aggiornato", fatto, fatto or stato())
        gc.vai(casa)
        togli(gc, riga, stato)

    gc.vai(casa)
    riga.scroll_into_view_if_needed()
    riga.locator("button", has_text="Installa").first.click()
    visto = aspetta(lambda: "Scarico" in riga.inner_text() and "MB" in riga.inner_text(), 60, 0.1)
    segna("si vede quanto ha scaricato", visto, riga.inner_text().replace("\n", " / "))
    foto("9-installa")
    aspetta(lambda: fermo(stato), 600, 1)
    fatto = aspetta(lambda: (x := stato())["siToglie"] and x["presenza"] == "presente" and x, 40, 1)
    segna("installato", fatto, fatto or stato())
    segna("ha la sua icona e il pulsante Apri", aspetta(lambda: riga.locator("button", has_text="Apri").count() == 1, 25)
          and aspetta(lambda: riga.locator("img").first.evaluate("i => i.naturalWidth") == 128, 10))
    foto("10-installato")
    if not fatto:
        subprocess.run(["winget", "list", nome, "--accept-source-agreements"])
        subprocess.run(["powershell", "-c", f"Get-StartApps | Where-Object Name -like '*{nome}*' | Format-List"])
    prima = processi()
    riga.locator("button", has_text="Apri").click()
    nuovi = aspetta(lambda: processi() - prima, 25, 1)
    segna("si apre dal suo pulsante", nuovi, sorted(nuovi or []))
    time.sleep(3)
    foto("11-aperto")
    for processo in nuovi or []:
        subprocess.run(["taskkill", "/IM", processo, "/F"], capture_output=True)
    u32.SetForegroundWindow(gc.h)
    if not vecchia:
        togli(gc, riga, stato)
    segna("nessun errore nella pagina", not gc.errori, gc.errori[:3])
    segna("si chiude", gc.chiudi())
    return gc


def processi():
    righe = subprocess.run(["tasklist", "/FO", "CSV", "/NH"], capture_output=True, text=True, errors="replace").stdout.splitlines()
    return {r.split('","')[0].strip('"') for r in righe} - {"tasklist.exe", "conhost.exe", "svchost.exe", "msedgewebview2.exe", "dllhost.exe", "WmiPrvSE.exe"}


def fermo(stato):
    return (stato().get("lavoro") or {}).get("fase") not in ("attesa", "scarico", "installo", "tolgo")


def togli(gc, riga, stato):
    riga.scroll_into_view_if_needed()
    riga.locator(".menu > button").click()
    riga.locator("[role=menuitem]", has_text="Disinstalla").click()
    gc.pagina.click("#domanda button[value=si]")
    segna("disinstallato", aspetta(lambda: stato()["presenza"] == "assente" and fermo(stato), 150, 1), stato())
    foto("12-disinstallato")


with sync_playwright() as p:
    solo = os.environ.get("GC_SOLO", "")
    for prova in [f for n, f in (("giochi", lambda: con_i_giochi(p)), ("programmi", lambda: programmi(p, *(os.environ.get("GC_PROGRAMMA") or "moonlight MoonlightGameStreamingProject.Moonlight 6.1.0.0").split()))) if solo in ("", n)]:
        try:
            gc = prova()
            print("--- diario\n" + gc.diario())
        except Exception as e:
            foto("guaio")
            segna("la prova è arrivata in fondo", False, repr(e)[:900])
            subprocess.run(["taskkill", "/IM", "GamingCenter.exe", "/F"], capture_output=True)
            for f in Path(os.environ.get("RUNNER_TEMP", os.environ["TEMP"])).glob("gc*/**/diario.txt"):
                print("--- diario\n" + f.read_text(encoding="utf-8"))

(USCITA / "esiti.json").write_text(json.dumps(esiti, ensure_ascii=False, indent=1), encoding="utf-8")
male = [n for n, bene in esiti if not bene]
print(f"\n{len(esiti) - len(male)} su {len(esiti)}", "tutto bene" if not male else f"da guardare: {male}")
sys.exit(1 if male else 0)
