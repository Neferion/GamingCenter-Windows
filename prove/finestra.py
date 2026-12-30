"""Prova il programma vero su un Windows vero: lo installa, gira le pagine, muove la finestra, lo lascia in background, installa e toglie
un programma, e alla fine lo aggiorna e lo disinstalla.

    python prove/finestra.py GamingCenter-Setup.exe [CARTELLA DEI RISULTATI]

Si collega al motore di Edge che sta dentro la finestra, quindi preme gli stessi pulsanti che premerebbe una persona. L'installatore si apre
senza diritti di amministratore, come quando qualcuno lo scarica e ci fa doppio clic.

Il Windows di GitHub è in inglese: l'installatore e la prima apertura si provano così, il resto in italiano, e in mezzo si cambia lingua.
"""
import base64
import ctypes
import io
import json
import os
import re
import shutil
import socket
import subprocess
import sys
import time
import urllib.request
import zipfile
from ctypes import wintypes
from pathlib import Path

import psutil
from PIL import ImageGrab
from playwright.sync_api import sync_playwright
from pywinauto import Desktop

from persona import Persona
from steam_finto import scatta

QUI = Path(__file__).parent
CASA = Path(os.environ["TEMP"]) / f"gc-prove-{int(time.time())}"
(CASA / "Download").mkdir(parents=True)
INSTALLATORE = Path(shutil.copy(sys.argv[1], CASA / "Download"))
CARTELLA = Path(os.environ["LOCALAPPDATA"]) / "Programs/Gaming Center"
EXE = CARTELLA / "GamingCenter.exe"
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


class Icona(ctypes.Structure):
    _fields_ = [("misura", wintypes.DWORD), ("di", wintypes.HWND), ("numero", wintypes.UINT), ("guid", ctypes.c_byte * 16)]


def icona(pid):
    """L'icona vicino all'orologio: dove sta, e la finestrella nascosta che riceve i suoi clic."""
    trovate = []

    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def guarda(h, _):
        di = wintypes.DWORD()
        u32.GetWindowThreadProcessId(h, ctypes.byref(di))
        if di.value == pid:
            for numero in range(1, 5):
                r = wintypes.RECT()
                if ctypes.windll.shell32.Shell_NotifyIconGetRect(ctypes.byref(Icona(ctypes.sizeof(Icona), h, numero)), ctypes.byref(r)) == 0:
                    trovate.append((h, numero, (r.left, r.top, r.right, r.bottom)))
        return True

    u32.EnumWindows(guarda, 0)
    return trovate[0] if trovate else None


def clic_icona(pid, tasto):
    """Lo stesso messaggio che manda Windows quando ci si clicca: l'icona vera può stare dietro la freccina."""
    h, numero, _ = icona(pid)
    u32.PostMessageW(h, 0x400 + 1024, numero, {"sinistro": 0x202, "destro": 0x205}[tasto])


def pulsante(classe, nome):
    """Il centro di un pulsante della barra delle applicazioni, o delle icone nascoste dietro la freccina."""
    for b in Desktop(backend="uia").window(class_name=classe).descendants(control_type="Button"):
        if b.element_info.name.startswith(nome) and b.rectangle().width() > 0:
            punto = b.rectangle().mid_point()
            return punto.x, punto.y
    return None


def tasto_windows(lettera):
    for codice, come in ((0x5B, 0), (ord(lettera), 0), (ord(lettera), 2), (0x5B, 2)):
        u32.keybd_event(codice, 0, come, 0)


def nel_centro(testo):
    """Qualcosa nel centro notifiche, già aperto: il centro del pezzo che comincia così."""
    for w in Desktop(backend="uia").windows():
        if w.element_info.name == "Notification Center":
            for e in w.descendants():
                if e.element_info.name.startswith(testo) and e.rectangle().width() > 0:
                    punto = e.rectangle().mid_point()
                    return punto.x, punto.y
    return None


def disturba():
    """Le macchine di GitHub nascono in «Non disturbare», un PC di casa no: lì gli avvisi si vedono arrivare."""
    tasto_windows("N")
    time.sleep(3)
    # Il centro notifiche si apre con il fuoco già su quel pulsante
    for come in (0, 2):
        u32.keybd_event(0x20, 0, come, 0)
    time.sleep(1)
    foto("0-centro-notifiche")
    tasto_windows("N")
    time.sleep(1)


def animazioni():
    """Le macchine di GitHub nascono anche con le animazioni spente, un PC di casa no: finché sono spente il trailer resta fermo apposta."""
    def come():
        accese = wintypes.BOOL()
        u32.SystemParametersInfoW(0x1042, 0, ctypes.byref(accese), 0)
        return "accese" if accese.value else "spente"

    prima = come()
    u32.SystemParametersInfoW(0x1043, 0, ctypes.c_void_p(1), 3)
    print(f"   animazioni di Windows: erano {prima}, adesso {come()}")


def menu_icona(gc):
    """Apre il menu dell'icona, e dice dove sta sullo schermo. Lontano dall'angolo, dove le notifiche lo coprirebbero."""
    u32.SetCursorPos(1000, 700)
    clic_icona(gc.processo.pid, "destro")
    trovati = []

    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def guarda(h, _):
        di = wintypes.DWORD()
        u32.GetWindowThreadProcessId(h, ctypes.byref(di))
        if di.value == gc.processo.pid and h != gc.h and u32.IsWindowVisible(h) and riquadro(h)[3] > 60:
            trovati.append(riquadro(h))
        return True

    def cerca():
        trovati.clear()
        u32.EnumWindows(guarda, 0)
        return trovati

    menu = aspetta(cerca, 5)
    time.sleep(0.6)
    return menu[0] if menu else None


def famiglia(pid):
    """Il programma e tutti i pezzi di Edge che si porta dietro."""
    capo = psutil.Process(pid)
    return [capo, *capo.children(recursive=True)]


def quanto_pesa(pid):
    return sum(p.memory_info().private for p in famiglia(pid)) / 2**20


def quanto_lavora(pid, secondi):
    """Quanti millisecondi di processore usa in un secondo, tutto insieme."""
    usato = lambda: sum(sum(p.cpu_times()[:2]) for p in famiglia(pid))
    prima = usato()
    time.sleep(secondi)
    return (usato() - prima) / secondi * 1000


class Programma:
    """Il Gaming Center aperto, con la pagina a portata di mano."""

    def __init__(self, p, cartella, steam=None, scheda=None):
        ambiente = dict(os.environ, GC_LINGUA="it", GC_CARTELLA=str(cartella), GC_EDGE=f"--remote-debugging-port={PORTA}")
        if scheda:
            # Qui una scheda video vera non c'è: si finge questa, ma le domande vanno ai siti veri
            ambiente["GC_SCHEDA"] = scheda
        if steam:
            ambiente["GC_STEAM"] = str(steam)
        self.cartella = Path(cartella)
        self.ambiente = ambiente
        self.p = p
        self.errori = []
        inizio = time.time()
        self.segui(Persona([str(EXE)], ambiente))
        self.avvio = time.time() - inizio

    def segui(self, processo):
        self.processo = processo
        self.h = aspetta(lambda: finestra(processo.pid), 60)
        self.attacca()

    def attacca(self):
        self.browser, self.pagina = aspetta(lambda: self.collega(self.p), 60, 0.5, "non mi collego alla finestra")
        self.pagina.on("pageerror", lambda e: self.errori.append(str(e)))
        self.pagina.on("console", lambda m: self.errori.append(m.text) if m.type == "error" and "404" not in m.text else None)
        self.pagina.wait_for_selector("#voci button", timeout=30000)

    @staticmethod
    def collega(p):
        """Se ci si collega prima che la pagina sia partita Playwright non la vede: allora si stacca e riprova."""
        browser = p.chromium.connect_over_cdp(f"http://127.0.0.1:{PORTA}")
        for pagina in browser.contexts[0].pages:
            if "gamingcenter" in pagina.url:
                return browser, pagina
        browser.close()
        return None

    def stacca(self):
        """Finché Playwright è collegato la pagina si crede sempre in vista, anche a finestra nascosta."""
        self.browser.close()

    def vai(self, dove, attesa=1.5):
        self.pagina.evaluate("d => { location.hash = '#/' + d; }", dove)
        time.sleep(attesa)

    def visibile(self):
        return bool(u32.IsWindowVisible(self.h))

    def ridotta(self):
        return bool(u32.IsIconic(self.h))

    def domanda(self):
        return self.pagina.locator("#saluto[open]").count() == 1

    def rispondi(self, strada, ricorda=False):
        if ricorda:
            self.pagina.check("#saluto input")
        self.pagina.click(f"#saluto button[value={strada}]")

    def riduci(self):
        """Dalla barra delle applicazioni, cioè con quello che manda Windows."""
        u32.PostMessageW(self.h, 0x112, 0xF020, 0)

    def ripristina(self):
        u32.ShowWindow(self.h, 9)
        aspetta(lambda: not self.ridotta(), 5)
        time.sleep(0.6)

    def scelte(self, **nuove):
        self.pagina.evaluate("n => import('./stato.js').then(m => m.scegli(n))", nuove)

    def via(self, comando=True):
        """La chiude come Alt+F4, o come la chiude un altro programma."""
        u32.PostMessageW(self.h, *((0x112, 0xF060) if comando else (0x10, 0)), 0)

    def chiudi(self):
        try:
            self.pagina.click("#finestra [data-cosa=chiudi]", timeout=5000)
            if aspetta(self.domanda, 3):
                self.rispondi("spegni")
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


def steam_aperto(pid):
    """E anche il numero del suo processo. Se finisce di colpo ci resta quello vecchio."""
    subprocess.run(["reg", "add", r"HKCU\Software\Valve\Steam\ActiveProcess", "/v", "pid", "/t", "REG_DWORD", "/d", str(pid), "/f"], check=True, capture_output=True)


# --- L'installatore ---

def finestre(titolo):
    """Le finestre aperte che cominciano così, con quello che c'è scritto dentro: [(finestra, [(pezzo, tipo, testo)])]."""
    trovate = []

    def leggi(h):
        testo, tipo = ctypes.create_unicode_buffer(600), ctypes.create_unicode_buffer(80)
        u32.SendMessageTimeoutW(h, 0xD, 600, testo, 2, 500, None)
        u32.GetClassNameW(h, tipo, 80)
        return h, tipo.value, testo.value

    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def guarda(h, _):
        if u32.IsWindowVisible(h) and leggi(h)[2].startswith(titolo):
            pezzi = []
            dentro = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)(lambda f, _: u32.IsWindowVisible(f) and pezzi.append(leggi(f)) or True)
            u32.EnumChildWindows(h, dentro, 0)
            trovate.append((h, pezzi))
        return True

    u32.EnumWindows(guarda, 0)
    return trovate


def scritto(titolo):
    return " / ".join(t.replace("\r\n", " ").replace("\n", " ") for _, pezzi in finestre(titolo) for _, _, t in pezzi if t)


def premi(titolo, *nomi, secondi=20):
    """Preme il pulsante con uno di questi nomi, quando c'è e si può premere."""
    def cerca():
        for _, pezzi in finestre(titolo):
            for h, tipo, testo in pezzi:
                if "Button" in tipo and testo.replace("&", "") in nomi and u32.IsWindowEnabled(h):
                    return h
        return None

    h = aspetta(cerca, secondi)
    if h:
        u32.PostMessageW(h, 0xF5, 0, 0)
    return h


def colori(h):
    """Quanti colori ci sono al centro della finestra: uno solo vuol dire che è vuota."""
    x, y, larga, alta = riquadro(h)
    punto = x + larga // 2, y + alta // 2
    pezzo = ImageGrab.grab((punto[0] - 40, punto[1] - 40, punto[0] + 40, punto[1] + 40))
    return len(pezzo.getcolors(6400) or [])


def porta_libera():
    with socket.socket() as filo:
        filo.settimeout(1)
        return filo.connect_ex(("127.0.0.1", PORTA)) != 0


def app_installata():
    """Come sta scritto nelle Impostazioni di Windows, in App installate."""
    dove = r"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{8B8ED0E1-A829-4798-BE78-AAC7CCA60605}_is1"
    righe = subprocess.run(["reg", "query", dove], capture_output=True, text=True).stdout.splitlines()
    return {r.split("    ")[1]: r.split("    ")[3] for r in righe if r.count("    ") >= 3}


def nel_menu_start():
    return subprocess.run(["powershell", "-NoProfile", "-c", "Get-StartApps | Where-Object Name -eq 'Gaming Center' | ForEach-Object { $_.AppID }"], capture_output=True, text=True).stdout.split()


SCRIVANIA = Path.home() / "Desktop/Gaming Center.lnk"


def installa(p):
    print("\n== L'installatore, su un Windows in inglese")
    titolo = "Setup - Gaming Center"
    ambiente = dict(os.environ, GC_CARTELLA=str(CASA / "prima"), GC_EDGE=f"--remote-debugging-port={PORTA}")
    lancio = Persona([str(INSTALLATORE)], ambiente)
    aspetta(lambda: finestre(titolo), 40)
    for nome, cosa, atteso, avanti in (("benvenuto", "si presenta, e parla la lingua di Windows", "without administrator rights", "Next"),
                                       ("cartella", "propone la cartella dei programmi di chi installa", str(CARTELLA), "Next"),
                                       ("desktop", "all'ultima pagina il pulsante dice Installa", "One last thing", "Install")):
        c_e = aspetta(lambda: atteso in scritto(titolo), 15)
        time.sleep(0.6)
        foto(f"i-{nome}")
        testo = scritto(titolo)
        segna(cosa, c_e and premi(titolo, avanti), testo[:200])
    segna("arriva in fondo", aspetta(lambda: "find me in the Start menu" in scritto(titolo), 120), scritto(titolo)[:260])
    time.sleep(1)
    foto("i-fatto")
    app = app_installata()
    segna("sta fra le app installate", app.get("DisplayName") == "Gaming Center" and app.get("DisplayVersion", "").startswith("1.") and "Neferion" in app.get("Publisher", ""),
          {k: app.get(k) for k in ("DisplayName", "DisplayVersion", "Publisher", "EstimatedSize")})
    segna("sta nel menu Start e sul desktop", aspetta(lambda: nel_menu_start() == ["Neferion.GamingCenter"], 20, 1) and SCRIVANIA.exists(), nel_menu_start())
    premi(titolo, "Finish")
    # Chi installa trova il programma già aperto, davanti a tutto
    aperto = aspetta(lambda: next((q.info["pid"] for q in psutil.process_iter(["pid", "exe"]) if q.info["exe"] and Path(q.info["exe"]) == EXE), None), 30)
    h = aspetta(lambda: finestra(aperto), 40, 0.05) if aperto else None
    inizio = time.time()
    segno = aspetta(lambda: (c := colori(h)) > 60 and c, 10, 0.05)
    subito = time.time() - inizio
    foto("i-aperto")
    segna("alla fine si apre da solo", h and lancio.wait(20) == 0, aperto)
    segna("mentre si prepara si vede il suo segno, non una finestra vuota", segno, f"dopo {subito:.1f} secondi, {segno} colori")
    trovata = aspetta(lambda: Programma.collega(p), 60, 0.5)
    pronta = trovata and trovata[1].wait_for_selector(".palco h1, .palco .gemma", timeout=60000)
    segna("la prima volta in assoluto si prepara, anche se ci mette di più", pronta, f"{time.time() - inizio:.1f} secondi")
    parla = pronta and (trovata[1].evaluate("document.documentElement.lang"), trovata[1].inner_text("#voci button >> nth=0"))
    segna("anche lui parla la lingua di Windows", parla == ("en", "Home"), parla)
    time.sleep(1)
    foto("i-aperto-dopo")
    if trovata:
        trovata[0].close()
    u32.PostMessageW(h, 0x10, 0, 0)
    time.sleep(2)
    subprocess.run(["taskkill", "/IM", "GamingCenter.exe", "/F"], capture_output=True)
    # Finito a forza, i pezzi di Edge ci mettono un po' ad andarsene, e tengono occupata la porta
    aspetta(porta_libera, 60, 0.5)


def aggiorna_e_togli(p):
    print("\n== Aggiornarlo e disinstallarlo")
    titolo = "Installazione di Gaming Center"
    base = CASA / "dopo"
    gc = Programma(p, base)
    gc.scelte(chiudendo="sfondo")
    gc.via()
    aspetta(lambda: not gc.visibile(), 5)
    vecchio = gc.processo.pid
    fatto_il = EXE.stat().st_ctime
    (CARTELLA / "appunti di una persona.txt").write_text("non sono tuoi")
    Persona([str(INSTALLATORE), "/LANG=it"], gc.ambiente)
    premi(titolo, "Avanti", secondi=40)
    time.sleep(1.2)
    testo = scritto(titolo)
    foto("i-aggiorna")
    segna("chi aggiorna non deve riscegliere la cartella", "Un'ultima cosa" in testo, testo[:200])
    premi(titolo, "Installa")
    segna("quello in background gli lascia il posto da solo", aspetta(lambda: gc.processo.poll() is not None, 30))
    segna("aggiornato", aspetta(lambda: "mi trovi nel menu Start" in scritto(titolo), 120), scritto(titolo)[:120])
    premi(titolo, "Fine")
    nuovo = aspetta(lambda: next((q.info["pid"] for q in psutil.process_iter(["pid", "exe"]) if q.info["exe"] and Path(q.info["exe"]) == EXE), None), 30)
    segna("e si riapre", nuovo and nuovo != vecchio and aspetta(lambda: finestra(nuovo), 40))
    time.sleep(4)

    # Si toglie dalle Impostazioni di Windows, che lanciano questo. Anche lui si fa lasciare il posto
    mie = Path(os.environ["LOCALAPPDATA"]) / "GamingCenter/impostazioni.json"
    mie.parent.mkdir(exist_ok=True)
    mie.write_text("{}")
    titolo = "Disinstallazione"
    togli_con = Persona([app_installata()["UninstallString"].strip('"')], gc.ambiente)
    aspetta(lambda: finestre(titolo), 20)
    time.sleep(1)
    foto("i-togli")
    print("   chiede:", scritto(titolo)[:300])
    premi(titolo, "Sì")
    chiede = aspetta(lambda: "le mie impostazioni" in scritto(titolo), 60)
    foto("i-togli-impostazioni")
    premi(titolo, "No")
    fine = aspetta(lambda: "non è più su questo PC" in scritto(titolo), 30)
    foto("i-tolto")
    premi(titolo, "OK")
    aspetta(lambda: togli_con.poll() is not None, 20)
    time.sleep(2)
    resta = [f.name for f in CARTELLA.glob("*")] if CARTELLA.exists() else []
    segna("disinstallato, e i file della persona restano", fine and resta == ["appunti di una persona.txt"], resta[:12])
    segna("le impostazioni si cancellano solo se si dice di sì", chiede and mie.exists())
    segna("dal menu Start e dal desktop è sparito", aspetta(lambda: not nel_menu_start(), 20, 1) and not SCRIVANIA.exists() and not app_installata())
    chiave = subprocess.run(["reg", "query", r"HKCU\Software\Classes\AppUserModelId\Neferion.GamingCenter"], capture_output=True)
    segna("nel registro non resta niente", chiave.returncode != 0)
    shutil.rmtree(CARTELLA, ignore_errors=True)
    return gc


def trailer(g, secondi):
    """Parte il trailer dietro al gioco scelto? Se no dice cosa si sa: se è stato chiesto alla rete, e se la pagina si crede in vista."""
    va = aspetta(lambda: g.evaluate("""(() => { const v = document.querySelector('.palco video');
        return v && v.currentTime > 7 && v.videoWidth ? `${v.videoWidth}x${v.videoHeight}, secondo ${v.currentTime.toFixed(1)}` : ''; })()"""), secondi)
    return (True, va) if va else (False, g.evaluate("""async () => {
        const palco = document.querySelector('.palco'), video = palco.querySelector('video'), cose = performance.getEntriesByType('resource');
        const visto = await new Promise(dice => {
            const occhio = new IntersectionObserver(voci => { occhio.disconnect(); dice(voci.map(v => v.intersectionRatio)); });
            occhio.observe(palco);
            setTimeout(() => dice('niente'), 3000);
        });
        return { visto, pagina: document.visibilityState, fermo: matchMedia('(prefers-reduced-motion: reduce)').matches,
            video: video && [video.currentTime, video.readyState, video.error?.message ?? ''], ora: Math.round(performance.now()), arrivate: cose.length,
            chieste: cose.filter(c => c.name.includes('store_trailers')).map(c => [c.name.split('?')[0].split('/').at(-1), Math.round(c.startTime), Math.round(c.duration), c.responseStatus]).slice(0, 20) };
    }"""))


def primi_avvii(p, volte):
    """La prima volta la cartella è vuota: nomi, copertine e trailer arrivano mentre la pagina si disegna. Il trailer deve partire lo stesso.

    Si lancia da GitHub scrivendo «avvii 15» al posto dei programmi da provare."""
    print(f"\n== Il primo avvio, {volte} volte")
    base = CASA / "gc-primo"
    subprocess.run([sys.executable, str(QUI / "steam_finto.py"), str(base / "steam")], check=True)
    for volta in range(1, volte + 1):
        gc = Programma(p, base / f"dati-{volta}", base / "steam", "NVIDIA GeForce RTX 4090|610.47")
        bene, come = trailer(gc.pagina, 25)
        if not bene:
            foto(f"30-primo-avvio-{volta}")
            for alto in (900, 0):
                gc.pagina.evaluate("y => { document.getElementById('pagina').scrollTop = y; }", alto)
                time.sleep(1)
            come["e dopo aver fatto scorrere la pagina"] = trailer(gc.pagina, 12)[0]
        segna(f"primo avvio {volta}, parte il trailer", bene, come)
        gc.scelte(chiudendo="normale")
        gc.chiudi()


def da_quella_di_prima(p):
    """Chi ha già la versione uscita prima, aperta in background, apre l'installatore nuovo. Il flusso di GitHub la mette nella cartella «prima»."""
    di_prima = next((QUI.parent / "prima").glob("*.exe"), None)
    if not di_prima:
        print("\n== Non c'è una versione di prima da cui partire")
        return None
    print("\n== Dalla versione di prima a questa")
    Persona([str(shutil.copy(di_prima, CASA / "Download/prima.exe")), "/VERYSILENT", "/SUPPRESSMSGBOXES"]).wait(240)
    numero = lambda: app_installata().get("DisplayVersion", "")
    era = numero()
    gc = Programma(p, CASA / "di-prima")
    gc.scelte(chiudendo="sfondo", trailer=False, volume=25)
    gc.via()
    segna("quella di prima si installa e resta in background", era and aspetta(lambda: not gc.visibile(), 10) and gc.processo.poll() is None, era)
    codice = Persona([str(INSTALLATORE), "/SILENT", "/SUPPRESSMSGBOXES"], gc.ambiente).wait(240)
    segna("lascia il posto a questa", codice == 0 and gc.processo.poll() is not None, f"{era} -> {numero()}")
    gc.stacca()
    aspetta(porta_libera, 60, 0.5)
    gc = Programma(p, CASA / "di-prima")
    ora = gc.pagina.evaluate("import('./stato.js').then(m => ({ versione: m.stato.versione, ...m.stato.scelte }))")
    segna("e le scelte restano", ora["versione"] == numero() and (ora["chiudendo"], ora["trailer"], ora["volume"]) == ("sfondo", False, 25), ora)
    segna("nessun errore nella pagina", not gc.errori, gc.errori[:3])
    gc.scelte(chiudendo="normale")
    segna("si chiude", gc.chiudi())
    return gc


def con_i_giochi(p):
    print("\n== Con una libreria di Steam (finta, ma con giochi veri)")
    base = CASA / "gc"
    shutil.rmtree(base, ignore_errors=True)
    subprocess.run([sys.executable, str(QUI / "steam_finto.py"), str(base / "steam")], check=True)
    gc = Programma(p, base / "dati", base / "steam", "NVIDIA GeForce RTX 4090|610.47")
    g = gc.pagina
    segna("si apre", gc.h and g, f"{gc.avvio:.1f} secondi")
    segna("trova i giochi", aspetta(lambda: g.locator(".fila .copertina").count() == 10, 30), g.locator(".fila .copertina").count())
    segna("arrivano le copertine", aspetta(lambda: g.evaluate("[...document.querySelectorAll('.fila .copertina img')].filter(i => i.naturalWidth > 100).length") == 10, 30))
    segna("parte il trailer", *trailer(g, 40))
    fermo = lambda: g.evaluate("document.querySelector('.palco video').paused")
    g.emulate_media(reduced_motion="reduce")
    si_ferma = aspetta(fermo, 5)
    g.emulate_media(reduced_motion="no-preference")
    segna("se si spengono le animazioni di Windows si ferma, e poi riprende da solo", si_ferma and aspetta(lambda: not fermo(), 5))
    time.sleep(1)
    foto("1-inizio")

    prima = riquadro(gc.h)
    cime = [cima(gc.h)]
    g.click("#finestra [data-cosa=riduci]")
    chiede = aspetta(gc.domanda, 5) and not gc.ridotta()
    time.sleep(0.4)
    foto("2-resto-in-background")
    g.keyboard.press("Escape")
    time.sleep(0.5)
    segna("quando si riduce chiede, e se ci si ripensa resta dov'è", chiede and not gc.ridotta() and gc.visibile() and not gc.domanda())
    # Il clic vero sull'icona vera, nella barra delle applicazioni: una volta riduce, la seconda riporta
    punto = aspetta(lambda: pulsante("Shell_TrayWnd", "Gaming Center"), 10, dillo="la barra delle applicazioni")
    topo(*punto, "giu", "su")
    chiede = aspetta(gc.domanda, 5)
    gc.rispondi("barra", ricorda=True)
    ridotta = aspetta(gc.ridotta, 5)
    topo(*punto, "giu", "su")
    segna("chiede anche dalla barra delle applicazioni, riduce e torna", chiede and ridotta and aspetta(lambda: not gc.ridotta(), 5), punto)
    time.sleep(0.6)
    g.click("#finestra [data-cosa=riduci]")
    segna("se la scelta è ricordata non chiede più", aspetta(gc.ridotta, 5) and not gc.domanda())
    gc.ripristina()
    segna("torna della stessa misura", riquadro(gc.h) == prima, f"{prima} {riquadro(gc.h)}")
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

    for nome in ("giochi", "scopri", "negozi", "mod", "strumenti", "emulatori", "cloud", "ia", "aggiornamenti", "impostazioni"):
        gc.vai(nome)
        if nome == "mod":
            loghi = aspetta(lambda: g.evaluate("[...document.querySelectorAll('.programma > img')].slice(0, 6).every(i => i.naturalWidth > 0)"), 20)
            segna("mod e addon, con i loghi di chi li fa", loghi and g.locator(".programma").count() == 13, g.locator(".gruppo h2").all_inner_texts())
            foto("mod")
        if nome == "aggiornamenti":
            aggiornamenti_di_steam(gc, base / "steam")
    del_driver(gc, "NVIDIA", "610.47")
    lingue(gc)
    gc.vai("impostazioni")
    segna("il PC si descrive", "GB di RAM" in g.inner_text("main"), g.locator(".regola", has_text="Questo PC").inner_text().replace("\n", " / "))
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
    aspetta(gc.ridotta, 5)
    secondo = Persona([str(EXE)], gc.ambiente)
    aspetta(lambda: not u32.IsIconic(gc.h), 15)
    time.sleep(1)
    segna("aprirlo due volte riporta avanti la prima finestra", secondo.poll() == 0 and u32.IsZoomed(gc.h) and u32.GetForegroundWindow() == gc.h)
    g.mouse.click(700, 20)
    segna("con il controller il bordo si vede anche dopo il mouse", g.evaluate(
        "(() => { const b = document.querySelector('.voci button'); b.focus({ focusVisible: true }); return b.matches(':focus-visible'); })()"))
    screenshot(gc)
    background(gc)
    segna("nessun errore nella pagina", not gc.errori, gc.errori[:3])

    # Riaperto, si ricorda che era a tutto schermo e quanto era grande prima. Parla un'altra lingua, e subito: l'Edge di prima può essere ancora lì
    scelte = base / "dati/impostazioni.json"
    scelte.write_text(json.dumps({**json.loads(scelte.read_text(encoding="utf-8")), "lingua": "en"}), encoding="utf-8")
    gc = Programma(p, base / "dati", base / "steam")
    segna("riaperto subito in un'altra lingua, parte lo stesso", gc.pagina.evaluate("document.documentElement.lang") == "en", f"{gc.avvio:.1f} secondi")
    time.sleep(1)
    grande = bool(u32.IsZoomed(gc.h)), cima(gc.h)
    gc.pagina.click("#finestra [data-cosa=ingrandisci]")
    aspetta(lambda: not u32.IsZoomed(gc.h), 5)
    time.sleep(1)
    segna("riaperto, torna com'era", grande == (True, 0) and riquadro(gc.h) == dopo and cima(gc.h) == 0, f"{grande} {riquadro(gc.h)} {cima(gc.h)}, {gc.avvio:.1f} secondi")
    gc.scelte(chiudendo="normale")
    segna("se si è scelto di chiudere, chiude senza chiedere", gc.chiudi())
    return gc


ITALIANO = re.compile(r"\b(il|gli|del|della|dei|con|per|che|non|sono|hai|nel|nella|questo|questa|tuo|tua|tuoi|qui|gioco|giochi|programma|programmi|aggiorna|installa|apri|chiudi|cerca|vedi"
                      r"|mostra|oggi|ieri|giorni|ore|è|già|più|può|così|perché)\b", re.I)
SCRITTE = """() => [...document.querySelectorAll('body *')].filter(n => !n.closest('.novita')).flatMap(n => [
    ...['aria-label', 'title', 'placeholder'].map(a => n.getAttribute(a)), ...[...n.childNodes].filter(f => f.nodeType === 3).map(f => f.textContent.trim())]).filter(Boolean)"""


TAGLIATE = """() => [...document.querySelectorAll('.voci button')].filter(b => {
    const era = b.getAttribute('aria-current');
    b.setAttribute('aria-current', 'page');
    const tagliata = b.scrollWidth > b.clientWidth;
    era || b.removeAttribute('aria-current');
    return tagliata;
}).map(b => b.textContent)"""


def giochi_da_aggiornare(gc):
    """La parte dei giochi nella pagina Aggiornamenti: cosa dice in cima, e il testo accanto a ogni nome."""
    parte = gc.pagina.locator(".gruppo", has=gc.pagina.locator("h2", has_text="Giochi"))
    if not parte.is_visible():
        return "", {}
    return parte.locator(":scope > div").first.inner_text().split("\n")[0], dict(zip(parte.locator(".nome").all_inner_texts(), parte.locator(".testo").all_inner_texts()))


MESI = "gennaio febbraio marzo aprile maggio giugno luglio agosto settembre ottobre novembre dicembre".split()


def aggiornamenti_di_steam(gc, steam):
    """Quello che dice Steam in quel momento, diviso come nella sua pagina dei download."""
    ora = time.localtime(int(re.search(r'"ScheduledAutoUpdate" "(\d+)"', (steam / "steamapps/appmanifest_1142710.acf").read_text(encoding="utf-8"))[1]))
    giorno = f"l'{ora.tm_mday}" if ora.tm_mday in (8, 11) else "il 1º" if ora.tm_mday == 1 else f"il {ora.tm_mday}"
    programmato = f"Programmato per {giorno} {MESI[ora.tm_mon - 1]} alle {ora.tm_hour:02}:{ora.tm_min:02}"
    # Hanno il segno dell'aggiornamento anche SpellForce 3 Versus Edition, che presta solo dei file, Stardew Valley, Proton e il suo runtime,
    # lasciati lì dallo Steam di un Linux, e una copia di ELDEN RING dimenticata in un'altra libreria
    dice = giochi_da_aggiornare(gc)
    segna("con Steam chiuso dice cosa gli restava da fare, e nient'altro", "Steam è chiuso" in dice[0]
          and dice[1] == {"Cyberpunk 2077": "Da aggiornare", "Path of Exile 2": "Da finire di scaricare", "Total War: WARHAMMER III": programmato}, dice)
    foto("aggiornamenti-steam-chiuso")
    for nome, numero in (("lasciato a metà da Linux", 413150), ("con un aggiornamento programmato", 1142710)):
        gc.vai(f"gioco/{numero}", 2.5)
        segna(f"un gioco {nome} si può avviare", gc.pagina.locator(".palco button", has_text="Gioca").count() == 1, gc.pagina.inner_text(".palco .detto").replace("\n", " "))
    gc.vai("aggiornamenti")

    diario = steam / "logs/content_log.txt"
    diario.parent.mkdir(exist_ok=True)

    def scrive(*righe):
        with open(diario, "a", encoding="utf-8", newline="\r\n") as f:
            f.writelines(f"[2026-12-30 18:16:00] {r}\n" for r in righe)
    # Un programma che non fa niente, e si chiama come lui
    subprocess.run(["powershell", "-NoProfile", "-c", "Add-Type -OutputType ConsoleApplication -OutputAssembly '" + str(steam / "steam.exe")
                    + "' -TypeDefinition 'class Steam { static void Main() { System.Threading.Thread.Sleep(600000); } }'"], check=True)
    processo = subprocess.Popen([str(steam / "steam.exe")])
    steam_aperto(processo.pid)
    scrive("Client version: 1797911874", "AppID 2694490 state changed : Update Required,Update Queued,Update Running,Update Started,")
    # In coda non c'è niente: chi scarica, chi ha un'ora fissata e chi no, nell'ordine in cui li mette Steam
    attesi = [("Path of Exile 2", "In download, 104,9 GB in tutto"), ("Total War: WARHAMMER III", programmato), ("Cyberpunk 2077", "Aggiornamento non programmato")]
    segna("si apre Steam e scarica: lo dice da solo, e non chiama in coda chi non lo è", aspetta(lambda: list(giochi_da_aggiornare(gc)[1].items()) == attesi, 8), giochi_da_aggiornare(gc))
    foto("aggiornamenti")
    scrive("AppID 1091500 state changed : Update Required,Fully Installed, (Update delayed for 32400 secs)")
    attesi[1:] = [("Cyberpunk 2077", "Programmato per il 31 dicembre alle 03:16"), attesi[1]]
    segna("Steam fissa un'ora: è quella, e viene prima chi tocca prima", aspetta(lambda: list(giochi_da_aggiornare(gc)[1].items()) == attesi, 8), giochi_da_aggiornare(gc))
    scrive("AppID 1091500 state changed : Update Required,Fully Installed,Update Queued, (Update delayed for 32390 secs)")
    segna("lo si fa partire a mano: adesso è in coda", aspetta(lambda: giochi_da_aggiornare(gc)[1].get("Cyberpunk 2077") == "Aggiornamento in coda", 8), giochi_da_aggiornare(gc))
    scrive("AppID 2694490 state changed : Update Required,Update Paused,Update Started,")
    segna("il download va in pausa", aspetta(lambda: giochi_da_aggiornare(gc)[1].get("Path of Exile 2") == "Download in pausa, 38%", 8), giochi_da_aggiornare(gc))
    scrive(*(f"AppID {numero} state changed : Fully Installed," for numero in (2694490, 1091500, 1142710)))
    segna("quando ha finito tutto non resta niente", aspetta(lambda: giochi_da_aggiornare(gc) == ("", {}), 8), giochi_da_aggiornare(gc))
    processo.kill()
    segna("si chiude Steam, e lo dice", aspetta(lambda: "Steam è chiuso" in giochi_da_aggiornare(gc)[0], 8), giochi_da_aggiornare(gc))


def steam_vero(p, app="4020"):
    """Il Gaming Center accanto a uno Steam vero che scarica: SteamCMD, quello di Valve per i server, che non chiede un account.

    Si lancia da GitHub scrivendo «steam» al posto dei programmi da provare."""
    print("\n== Accanto a uno Steam vero che scarica")
    base = CASA / "steamcmd"
    zipfile.ZipFile(io.BytesIO(urllib.request.urlopen("https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip", timeout=60).read())).extractall(base)
    comando = [str(base / "steamcmd.exe"), "+login", "anonymous", "+app_info_update", "1"]
    for _ in range(2):
        subprocess.run([*comando, "+quit"], capture_output=True, timeout=300)
    gc = Programma(p, CASA / "gc-vero", base, "NVIDIA GeForce RTX 4090|610.47")
    gc.vai("aggiornamenti")

    def scarica():
        processo = subprocess.Popen([*comando, "+app_update", app, "+quit"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        steam_aperto(processo.pid)
        return processo
    dice = lambda: next(iter(giochi_da_aggiornare(gc)[1].values()), "")
    stati = lambda: [r for r in (base / "logs/content_log.txt").read_text(encoding="utf-8", errors="replace").splitlines() if f"AppID {app} state changed" in r][-1]
    segna("a Steam chiuso non inventa niente", giochi_da_aggiornare(gc) == ("Steam è chiuso. Aprilo per sapere se i giochi hanno aggiornamenti.", {}), giochi_da_aggiornare(gc))
    processo = scarica()
    segna("comincia a scaricare", aspetta(lambda: "Update Running" in stati() and dice().startswith("In download"), 40), (dice(), stati()))
    segna("dice quanto c'è da scaricare", aspetta(lambda: " GB in tutto" in dice(), 20), dice())
    time.sleep(5)
    foto("40-scarica")
    subprocess.run(["taskkill", "/F", "/T", "/PID", str(processo.pid)], capture_output=True)
    chiuso = aspetta(lambda: "Steam è chiuso" in giochi_da_aggiornare(gc)[0] and dice() == "Da finire di scaricare", 8)
    segna("se si chiude di colpo non dice più che scarica", chiuso, (giochi_da_aggiornare(gc), stati()))
    foto("41-chiuso-di-colpo")
    processo = scarica()
    segna("si riapre, e riprende", aspetta(lambda: " GB in tutto" in dice(), 40), dice())
    finito = aspetta(lambda: processo.poll() is not None, 420, 1)
    segna("finisce, e fra gli aggiornamenti non c'è più", finito and aspetta(lambda: not giochi_da_aggiornare(gc)[1], 8), (giochi_da_aggiornare(gc), stati()))
    segna("nessun errore nella pagina", not gc.errori, gc.errori)
    gc.scelte(chiudendo="normale")
    gc.chiudi()
    return gc


def stretta(gc):
    """Alla misura più piccola che Windows lascia fare, i nomi del menu ci stanno tutti, anche in grassetto."""
    x, y, larga, alta = riquadro(gc.h)
    u32.SetWindowPos(gc.h, 0, x, y, 300, 300, 0x14)
    time.sleep(1)
    misura, tagliate = riquadro(gc.h)[2:], gc.pagina.evaluate(TAGLIATE)
    foto(f"21-stretta-{gc.pagina.evaluate('document.documentElement.lang')}")
    u32.SetWindowPos(gc.h, 0, x, y, larga, alta, 0x14)
    time.sleep(0.6)
    segna("nella finestra più piccola i nomi del menu ci stanno", misura[0] < 1000 and not tagliate and riquadro(gc.h) == (x, y, larga, alta), f"{misura} {tagliate}")


def lingue(gc):
    """Dalle Impostazioni si passa all'inglese e si torna indietro. In inglese si guarda ogni scritta di ogni pagina."""
    g = gc.pagina
    stretta(gc)
    gc.vai("impostazioni")
    g.click("button[lang=en]")
    segna("dalle Impostazioni si passa all'inglese", aspetta(lambda: g.inner_text("main h1") == "Settings" and g.evaluate("document.documentElement.lang") == "en", 15), g.inner_text("main h1"))
    time.sleep(3)
    foto("21-settings")
    avanzi = {}
    for nome in ("inizio", "giochi", "screenshot", "scopri", "negozi", "mod", "strumenti", "emulatori", "cloud", "ia", "aggiornamenti", "impostazioni", "gioco/1091500"):
        gc.vai(nome, 4 if nome in ("scopri", "gioco/1091500") else 1.2)
        if italiane := [t for t in g.evaluate(SCRITTE) if ITALIANO.search(t)]:
            avanzi[nome] = italiane[:4]
        if nome in ("strumenti", "aggiornamenti"):
            foto(f"21-{nome}")
    segna("in inglese non resta niente di italiano", not avanzi, avanzi)
    stretta(gc)
    segna("anche Steam racconta i giochi in inglese", aspetta(lambda: "open-world" in g.inner_text(".racconto"), 10), g.inner_text(".racconto")[:120])
    menu_icona(gc)
    foto("21-menu")
    topo(300, 300, "giu", "su")
    scelta = json.loads((gc.cartella / "impostazioni.json").read_text(encoding="utf-8")).get("lingua")
    gc.vai("impostazioni")
    g.click("button[lang=it]")
    segna("e si torna all'italiano", aspetta(lambda: g.inner_text("main h1") == "Impostazioni", 15) and scelta == "en", scelta)
    time.sleep(3)


def del_driver(gc, chi, ho):
    """Quello che dice del driver, dopo aver chiesto al sito vero di chi fa la scheda."""
    gc.vai("aggiornamenti")
    riga = gc.pagina.locator(".gruppo", has_text="Scheda video").locator(".programma")
    detto = aspetta(lambda: (x := riga.inner_text().replace("\n", " ")) and f"hai il {ho}, è uscito il" in x and x, 40) or riga.inner_text().replace("\n", " ")
    segna(f"{chi} dice qual è l'ultimo driver", f"hai il {ho}, è uscito il" in detto, detto)
    foto(f"driver-{chi}")


HDR = r"""
Add-Type -ReferencedAssemblies PresentationCore, WindowsBase, System.Xaml -TypeDefinition @'
using System; using System.IO; using System.Windows.Media; using System.Windows.Media.Imaging;
public static class Scatto { public static void Fai(string file, int larga, int alta) {
    // Quattro strisce: grigio, 80 candele, il bianco di un gioco a 203, un sole a 1000
    var luci = new float[] { 0.18f * 2.5375f, 1f, 2.5375f, 12.5f };
    var punti = new float[larga * alta * 4];
    for (var y = 0; y < alta; y++) for (var x = 0; x < larga; x++) { var i = (y * larga + x) * 4; punti[i] = punti[i + 1] = punti[i + 2] = luci[x * 4 / larga]; punti[i + 3] = 1f; }
    var codice = new WmpBitmapEncoder { ImageQualityLevel = 1f };
    codice.Frames.Add(BitmapFrame.Create(BitmapSource.Create(larga, alta, 96, 96, PixelFormats.Rgba128Float, null, punti, larga * 16)));
    using (var f = File.Create(file)) codice.Save(f);
} }
'@
[Scatto]::Fai('FILE', 3840, 2160)
"""


def screenshot(gc):
    """Gli screenshot veri nelle cartelle vere: la NVIDIA App in SDR e in HDR, Xbox Game Bar, un gioco che ha la sua cartella."""
    g = gc.pagina
    video, documenti = Path.home() / "Videos", Path.home() / "Documents"
    nvidia = video / "NVIDIA/Cyberpunk 2077"
    scatta(nvidia / "Cyberpunk 2077 Screenshot 2026.12.26 - 21.00.00.00.png", 1, (60, 200, 255), 3840, 2160)
    scatta(video / "Captures/ELDEN RING™ 2026-12-20 21-33-12.png", 7, (160, 255, 120))
    scatta(documenti / "My Games/FINAL FANTASY XIV - A Realm Reborn/screenshots/ffxiv_01.png", 3, (150, 120, 255))
    scatta(Path.home() / "Pictures/Vacanze/mare.png", 1, (255, 255, 255))
    hdr = nvidia / "Cyberpunk 2077 Screenshot 2026.12.27 - 21.00.00.00.jxr"
    fatto = subprocess.run(["powershell", "-NoProfile", "-EncodedCommand", base64.b64encode(HDR.replace("FILE", str(hdr)).encode("utf-16-le")).decode()], capture_output=True, text=True)
    print("   lo screenshot in HDR:", hdr.stat().st_size if hdr.exists() else fatto.stderr[-600:])

    gc.vai("screenshot", 2)
    album = lambda: [r.replace("\n", " ") for r in g.locator(".raccolta").all_inner_texts()]
    segna("ogni gioco ha il suo album", aspetta(lambda: [a.split(" ")[0] for a in album()] == ["Cyberpunk", "FINAL", "ELDEN"], 10), album())
    segna("si vedono tutti, anche quelli in HDR", aspetta(lambda: g.evaluate(
        "(() => { const i = [...document.querySelectorAll('.raccolta img')]; return i.length === 6 && i.every(x => x.naturalWidth >= 600); })()"), 30),
          g.evaluate("[...document.querySelectorAll('.raccolta img')].map(i => `${i.naturalWidth}x${i.naturalHeight}`)"))
    foto("13-album")
    g.click(".raccolta >> nth=0")
    segna("in un album ci sono quelli di Steam e quelli di NVIDIA", aspetta(lambda: g.locator(".scatti button").count() == 9, 10), g.inner_text(".azioni").replace("\n", " / "))
    time.sleep(1)
    foto("14-un-album")
    leggi = """async quanto => {
        const album = await import('./ponte.js').then(m => m.chiedi('screenshot.album', { album: '1091500' }));
        const inizio = performance.now(), img = new Image();
        img.src = `cattura/${album.catture[0].chiave}/${quanto}`;
        await img.decode();
        const tela = new OffscreenCanvas(img.naturalWidth, img.naturalHeight).getContext('2d');
        tela.drawImage(img, 0, 0);
        return { misura: `${img.naturalWidth}x${img.naturalHeight}`, ms: Math.round(performance.now() - inizio), luci: [1, 3, 5, 7].map(x => tela.getImageData(img.naturalWidth * x / 8, img.naturalHeight / 2, 1, 1).data[1]) };
    }"""
    for quanto, misura in (("grande", "3840x2160"), ("piccola", "640x360")):
        esito = aspetta(lambda: g.evaluate(leggi, quanto), 20, dillo="HDR")
        # Il grigio resta grigio, il bianco del gioco è quasi bianco, e il sole è più bianco ancora
        attesi = [118, 169, 238, 255]
        segna(f"lo screenshot in HDR ha le luci giuste ({quanto})", esito and esito["misura"] == misura and all(abs(a - b) <= 3 for a, b in zip(esito["luci"], attesi)), esito)
    g.click(".scatti button >> nth=1")
    segna("si guarda a tutta finestra", aspetta(lambda: g.evaluate("[...document.querySelectorAll('#cinema img')].at(-1)?.naturalWidth") == 3840, 15), g.inner_text("#cinema .piede").replace("\n", " / "))
    foto("15-guarda")
    g.locator("#cinema button", has_text="Mostra nella cartella").click()
    aperta = aspetta(lambda: finestra_di("Cyberpunk 2077"), 15)
    segna("si apre la sua cartella", aperta)
    scelti = lambda: [e.element_info.name for e in Desktop(backend="uia").window(handle=aperta).descendants(control_type="ListItem") if e.is_selected()]
    scelto = aspetta(scelti, 8, dillo="il file scelto")
    foto("16-cartella")
    if not scelto:
        # La prima finestra di Esplora file qui ci mette un'eternità ad aprirsi, e intanto si scorda cosa scegliere
        print("   al primo colpo non sceglie il file: riprovo")
        u32.SetForegroundWindow(gc.h)
        g.locator("#cinema button", has_text="Mostra nella cartella").click()
        scelto = aspetta(scelti, 8, dillo="il file scelto")
        foto("16-cartella-2")
    segna("con il file già scelto", scelto and scelto[0].startswith("Cyberpunk 2077 Screenshot 2026.12.26"), scelto)
    if aperta:
        u32.PostMessageW(aperta, 0x10, 0, 0)
    g.keyboard.press("Escape")
    gc.vai("gioco/1091500", 3)
    segna("ci sono anche nella scheda del gioco", aspetta(lambda: g.locator(".scheda .scatti button").count() == 6, 10))
    u32.SetForegroundWindow(gc.h)


def finestra_di(titolo):
    """Una finestra di Esplora file con questa cartella."""
    trovate = []

    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def guarda(h, _):
        testo, classe = ctypes.create_unicode_buffer(200), ctypes.create_unicode_buffer(80)
        u32.GetWindowTextW(h, testo, 200)
        u32.GetClassNameW(h, classe, 80)
        if classe.value == "CabinetWClass" and testo.value.startswith(titolo):
            trovate.append(h)
        return True

    u32.EnumWindows(guarda, 0)
    return trovate[0] if trovate else None


def background(gc):
    """Si chiude ma resta vicino all'orologio, non pesa, torna quando serve, e se si apre una versione più nuova le lascia il posto."""
    g = gc.pagina
    gc.vai("inizio", 3)
    grande = bool(u32.IsZoomed(gc.h))
    aspetta(lambda: g.evaluate("(() => { const v = document.querySelector('.palco video'); return v && !v.paused; })()"), 30, dillo="il trailer")
    g.evaluate("""() => {
        window.viste = [];
        document.addEventListener('visibilitychange', () => window.viste.push(document.hidden ? [...document.querySelectorAll('video')].filter(v => !v.paused).length : 'torna'));
    }""")
    sveglio = quanto_pesa(gc.processo.pid), quanto_lavora(gc.processo.pid, 5)
    gc.via()
    chiede = aspetta(gc.domanda, 5)
    time.sleep(0.4)
    foto("17-chiudo-o-resto")
    gc.rispondi("sfondo", ricorda=True)
    nascosta = aspetta(lambda: not gc.visibile(), 5)
    time.sleep(2)
    foto("18-in-background")
    dove = icona(gc.processo.pid)
    segna("quando si chiude chiede, e può restare in background", chiede and nascosta and gc.processo.poll() is None and dove, dove)
    gc.stacca()
    time.sleep(5)
    lavora = quanto_lavora(gc.processo.pid, 20)
    segna("in background non dà fastidio ai giochi", lavora < 20,
          f"processore {sveglio[1]:.0f} -> {lavora:.1f} ms al secondo; memoria {sveglio[0]:.0f} -> {quanto_pesa(gc.processo.pid):.0f} MB")
    clic_icona(gc.processo.pid, "sinistro")
    aspetta(gc.visibile, 5)
    time.sleep(1)
    gc.attacca()
    g = gc.pagina
    segna("nascosta, la pagina si ferma, e poi riprende", g.evaluate("window.viste") == [0, "torna"], g.evaluate("window.viste"))
    segna("un clic sull'icona e torna com'era", aspetta(gc.visibile, 5) and bool(u32.IsZoomed(gc.h)) == grande and aspetta(lambda: not g.evaluate("document.hidden"), 5),
          "davanti a tutte" if u32.GetForegroundWindow() == gc.h else "non è davanti")
    time.sleep(1)
    gc.via(comando=False)
    segna("la seconda volta non chiede", aspetta(lambda: not gc.visibile(), 5) and not gc.domanda())
    acceso(1091500)
    time.sleep(4)
    acceso(0)
    time.sleep(14)
    segna("un gioco che si apre e si chiude non la fa ricomparire", not gc.visibile())
    # Come farebbe una persona: la freccina, e poi l'icona
    freccina = aspetta(lambda: pulsante("Shell_TrayWnd", "Show Hidden Icons"), 5, dillo="la freccina")
    if freccina:
        topo(*freccina, "giu", "su")
        sua = aspetta(lambda: pulsante("TopLevelWindowForOverflowXamlIsland", "Gaming Center"), 8, dillo="l'icona")
        time.sleep(0.6)
        foto("18-freccina")
        if sua:
            topo(*sua, "giu", "su")
            tornata = aspetta(gc.visibile, 5)
            time.sleep(1)
            segna("con il clic vero sull'icona torna davanti a tutte", tornata and u32.GetForegroundWindow() == gc.h, sua)
            gc.via()
            aspetta(lambda: not gc.visibile(), 5)
    print("   il menu:", menu_icona(gc))
    foto("19-menu")
    topo(300, 300, "giu", "su")
    secondo = Persona([str(EXE)], gc.ambiente)
    segna("aprirlo di nuovo la riporta", aspetta(gc.visibile, 15) and secondo.wait(10) == 0)

    # Quello in background è di una versione di prima: chi apre la nuova vede la nuova
    gc.via()
    aspetta(lambda: not gc.visibile(), 5)
    aperto = gc.cartella / "aperto.json"
    aperto.write_text(json.dumps({"versione": "0.0.1", "processo": gc.processo.pid}))
    nuovo = Persona([str(EXE)], gc.ambiente)
    lasciato = aspetta(lambda: gc.processo.poll() is not None, 25)
    gc.segui(nuovo)
    segna("una versione più nuova prende il posto di quella in background", lasciato and gc.visibile() and nuovo.poll() is None)
    time.sleep(1)

    # Dal menu dell'icona si chiude davvero: «Chiudi tutto» è l'ultima voce
    x, y, larga, alta = menu_icona(gc)
    foto("20-menu")
    topo(x + larga / 2, y + alta - 20, "giu", "su")
    segna("dal menu dell'icona si chiude tutto", aspetta(lambda: gc.processo.poll() is not None, 20))


def programmi(p, quale, numero="", vecchia=""):
    print(f"\n== Un PC senza Steam, e winget al lavoro su «{quale}»")
    base = CASA / "gc-nuovo"
    shutil.rmtree(base, ignore_errors=True)
    subprocess.run(["reg", "delete", r"HKCU\Software\Valve", "/f"], capture_output=True)
    if vecchia:
        # Una versione di prima, messa dal prompt: così c'è qualcosa da aggiornare
        fatto = subprocess.run(["winget", "install", "--id", numero, "--version", vecchia, "--exact", "--silent", "--accept-package-agreements", "--accept-source-agreements"], capture_output=True)
        print(f"   {numero} {vecchia} dal prompt: codice {fatto.returncode}")
    gc = Programma(p, base, scheda="AMD Radeon RX 7900 XTX|26.9.2")
    g = gc.pagina
    del_driver(gc, "AMD", "26.9.2")
    gc.vai("inizio")
    leggi = "id => import('./stato.js').then(m => { const p = m.stato.programmi.get(id); return { ...p, controllato: m.stato.controllato, guaio: m.stato.guaio }; })"
    stato = lambda: g.evaluate(leggi, quale)
    nome = g.evaluate("id => import('./stato.js').then(m => m.vociCatalogo().find(p => p.id === id).nome)", quale)
    casa = next(z for z in ("negozi", "mod", "strumenti", "emulatori", "cloud", "ia") if g.evaluate(
        "([z, id]) => import('./stato.js').then(m => m.vociCatalogo().some(p => p.id === id && p.sezione === z))", [z, quale]))
    riga = g.locator(".programma", has=g.locator(".nome", has_text=nome)).first

    segna("accoglie chi non ha Steam", aspetta(lambda: "A cosa giochi oggi?" in g.inner_text(".palco"), 15))
    time.sleep(3)
    foto("7-senza-steam")
    s = aspetta(lambda: (x := stato())["controllato"] and x, 180, 0.5)
    segna("winget risponde", s and not s["guaio"], s)

    if vecchia:
        segna("vede la versione vecchia", s and s["presenza"] == "daAggiornare" and s["versione"].startswith(vecchia[:3]), f"{s.get('versione')} -> {s.get('ultima')}")
        gc.vai("aggiornamenti")
        foto("8-da-aggiornare")
        riga.locator("button", has_text="Aggiorna").first.click()
        aspetta(lambda: not fermo(stato), 10, 0.1)
        # Anche dal menu dell'icona: se sta lavorando torna e lo dice, invece di fermarsi a metà
        g.click("#finestra [data-cosa=chiudi]")
        aspetta(gc.domanda, 5)
        gc.rispondi("sfondo")
        aspetta(lambda: not gc.visibile(), 5)
        x, y, larga, alta = menu_icona(gc)
        foto("8-menu")
        topo(x + larga / 2, y + alta - 20, "giu", "su")
        avverte = aspetta(gc.domanda, 5) and g.inner_text("#saluto")
        segna("dal menu dell'icona non si ferma un'installazione senza dirlo", avverte and nome in avverte and gc.visibile())
        gc.rispondi("resta")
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
    # Chi chiude a metà viene avvertito. Se resta in background l'installazione finisce, e Windows lo dice
    g.click("#finestra [data-cosa=chiudi]")
    avverte = aspetta(gc.domanda, 5) and g.inner_text("#saluto")
    foto("9-installa")
    gc.rispondi("sfondo")
    nascosta = aspetta(lambda: not gc.visibile(), 5)
    aspetta(lambda: fermo(stato), 600, 0.5)
    time.sleep(2)
    foto("9-avviso")
    segna("chiuso a metà avverte, e in background finisce", nome in avverte and nascosta and stato()["lavoro"]["fase"] == "finito", avverte.replace("\n", " / "))
    # L'avviso resta nel centro notifiche, e cliccandoci si torna dal programma appena installato
    tasto_windows("N")
    avviso = aspetta(lambda: nel_centro(f"{nome} è installato"), 8, dillo="l'avviso")
    time.sleep(0.5)
    foto("9-centro-notifiche")
    segna("Windows dice che ha finito", avviso, avviso)
    gc.vai("giochi", 0.5)
    if avviso:
        topo(*avviso, "giu", "su")
        segna("cliccando l'avviso si torna dal programma", aspetta(lambda: gc.visibile() and g.evaluate("location.hash") == f"#/{casa}", 8), "davanti a tutte" if u32.GetForegroundWindow() == gc.h else "non è davanti")
    else:
        tasto_windows("N")
        clic_icona(gc.processo.pid, "sinistro")
        aspetta(gc.visibile, 5)
    time.sleep(1)
    gc.vai(casa)
    fatto = aspetta(lambda: (x := stato())["presenza"] == "presente" and x, 40, 1)
    segna("installato", fatto, fatto or stato())
    if stato()["lavoro"]["fase"] == "fallito":
        racconto_di_winget()
    elif not aspetta(lambda: stato()["siToglie"], 40, 1):
        # Succede: c'è, ma winget non lo riconosce. Allora si toglie da Windows
        print(f"   winget non riconosce {nome}. Fra le app installate c'è:")
        for ramo in ("HKLM", "HKCU"):
            for bit in ("64", "32"):
                fuori = subprocess.run(["reg", "query", ramo + r"\Software\Microsoft\Windows\CurrentVersion\Uninstall", "/s", "/f", nome, f"/reg:{bit}"], capture_output=True, text=True, errors="replace").stdout
                print(f"   {ramo} {bit}: " + " | ".join(r.strip() for r in fuori.splitlines() if r.strip()))
    segna("ha la sua icona e il pulsante Apri", aspetta(lambda: riga.locator("button", has_text="Apri").count() == 1, 25)
          and aspetta(lambda: riga.locator("img").first.evaluate("i => i.naturalWidth") == 128, 10))
    foto(f"10-installato-{quale}")
    if not fatto:
        subprocess.run(["winget", "list", nome, "--accept-source-agreements"])
        subprocess.run(["powershell", "-c", f"Get-StartApps | Where-Object Name -like '*{nome}*' | Format-List"])
    prima = processi()
    riga.locator("button", has_text="Apri").click()
    nuovi = aspetta(lambda: processi() - prima, 25, 1)
    segna("si apre dal suo pulsante", nuovi, sorted(nuovi or []))
    time.sleep(3)
    foto(f"11-aperto-{quale}")
    if not nuovi:
        errori = "Get-WinEvent -FilterHashtable @{LogName='Application'; Level=2; StartTime=(Get-Date).AddMinutes(-2)} -ErrorAction SilentlyContinue | Select-Object -First 3 | Format-List ProviderName,Message"
        print("   era già aperto:", sorted(x for x in processi() if quale[:5] in x.lower()))
        print("   " + subprocess.run(["powershell", "-c", errori], capture_output=True, text=True, errors="replace").stdout.strip().replace("\n", "\n   "))
    for processo in nuovi or []:
        subprocess.run(["taskkill", "/IM", processo, "/F"], capture_output=True)
    u32.SetForegroundWindow(gc.h)
    if not vecchia:
        togli(gc, riga, stato)
    segna("nessun errore nella pagina", not gc.errori, gc.errori[:3])
    segna("si chiude", gc.chiudi())
    return gc


def racconto_di_winget():
    """Quello che il motore di winget ha scritto nel suo diario, quando un'installazione non va."""
    diari = sorted((Path(os.environ["TEMP"]) / "WinGet").rglob("*.log"), key=lambda f: f.stat().st_mtime)
    print("   i diari di winget:", [str(f) for f in diari[-4:]])
    for diario in diari[-2:]:
        print("--- " + diario.name + "\n   " + "\n   ".join(diario.read_text(encoding="utf-8", errors="replace").splitlines()[-130:]))


def processi():
    """I programmi aperti, senza quelli di Windows che vanno e vengono per conto loro."""
    dove = {p.info["name"]: (p.info["exe"] or "").lower() for p in psutil.process_iter(["name", "exe"])}
    return {n for n, file in dove.items() if file and not file.startswith("c:\\windows") and "defender" not in file and n != "msedgewebview2.exe"}


def fermo(stato):
    return (stato().get("lavoro") or {}).get("fase") not in ("attesa", "scarico", "installo", "tolgo")


def togli(gc, riga, stato):
    riga.scroll_into_view_if_needed()
    riga.locator(".menu > button").click()
    riga.locator("[role=menuitem]", has_text="Disinstalla").click()
    if not stato()["siToglie"]:
        aperte = aspetta(lambda: [x.info["name"] for x in psutil.process_iter(["name"]) if x.info["name"] == "SystemSettings.exe"], 20)
        time.sleep(4)
        foto("12-da-windows")
        segna("per toglierlo apre le app installate di Windows", aperte, aperte)
        subprocess.run(["taskkill", "/IM", "SystemSettings.exe", "/F"], capture_output=True)
        return
    gc.pagina.click("#domanda button[value=si]")
    segna("disinstallato", aspetta(lambda: stato()["presenza"] == "assente" and fermo(stato), 150, 1), stato())
    foto("12-disinstallato")


with sync_playwright() as p:
    disturba()
    animazioni()
    solo = os.environ.get("GC_SOLO", "")
    try:
        installa(p)
    except Exception as e:
        foto("i-guaio")
        segna("l'installazione è arrivata in fondo", False, repr(e)[:900])
    if not EXE.exists():
        # Il resto si può provare lo stesso
        subprocess.run(["taskkill", "/IM", f"{INSTALLATORE.stem}*", "/F"], capture_output=True)
        Persona([str(INSTALLATORE), "/VERYSILENT", "/SUPPRESSMSGBOXES"]).wait(120)
    quali = os.environ.get("GC_PROGRAMMA") or "moonlight MoonlightGameStreamingProject.Moonlight 6.1.0.0"
    for prova in [f for n, f in (("giochi", lambda: con_i_giochi(p)), *(("programmi", lambda q=q.split(): primi_avvii(p, int(q[1])) if q[0] == "avvii" else steam_vero(p, *q[1:]) if q[0] == "steam" else programmi(p, *q)) for q in quali.split(",")),
                                 ("installatore", lambda: aggiorna_e_togli(p)), ("prima", lambda: da_quella_di_prima(p))) if solo in ("", n)]:
        try:
            if gc := prova():
                print("--- diario\n" + gc.diario())
        except Exception as e:
            foto("guaio")
            segna("la prova è arrivata in fondo", False, repr(e)[:900])
            subprocess.run(["taskkill", "/IM", "GamingCenter.exe", "/F"], capture_output=True)
            for f in CASA.glob("gc*/**/diario.txt"):
                print("--- diario\n" + f.read_text(encoding="utf-8"))

(USCITA / "esiti.json").write_text(json.dumps(esiti, ensure_ascii=False, indent=1), encoding="utf-8")
male = [n for n, bene in esiti if not bene]
print(f"\n{len(esiti) - len(male)} su {len(esiti)}", "tutto bene" if not male else f"da guardare: {male}")
sys.exit(1 if male else 0)
