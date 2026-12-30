"""Curiosità: come scrive i suoi file lo Steam vero mentre scarica. Usa SteamCMD, lo strumento di Valve per i server."""
import ctypes, glob, io, json, os, re, subprocess, sys, time, urllib.request, winreg, zipfile
from ctypes import wintypes
from pathlib import Path

base = Path(sys.argv[1]); base.mkdir(parents=True, exist_ok=True)
APP = sys.argv[2] if len(sys.argv) > 2 else "4020"
grande = ctypes.windll.kernel32.GetCompressedFileSizeW
grande.argtypes, grande.restype = [wintypes.LPCWSTR, ctypes.POINTER(wintypes.DWORD)], wintypes.DWORD

def occupa(f):
    alto = wintypes.DWORD(0); basso = grande(str(f), ctypes.byref(alto)); return (alto.value << 32) + basso

def registro(dove=r"Software\Valve\Steam", rientro=1):
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, dove) as k:
            n, v, _ = winreg.QueryInfoKey(k)
            for i in range(v): print("  " * rientro, "=".join(map(str, winreg.EnumValue(k, i)[:2])))
            for i in range(n):
                s = winreg.EnumKey(k, i); print("  " * rientro, f"[{s}]"); registro(dove + "\\" + s, rientro + 1)
    except OSError as e: print("  " * rientro, "niente:", dove, e)

def scheda(n):
    f = base / f"steamapps/appmanifest_{n}.acf"
    if not f.exists(): return "manca"
    t = f.read_text(encoding="utf-8", errors="replace")
    return " ".join(f"{c}={(re.search(rf'\"{c}\"\s+\"([^\"]*)\"', t) or [0, '-'])[1]}" for c in ("StateFlags", "buildid", "TargetBuildID", "BytesToDownload", "BytesDownloaded", "BytesToStage", "BytesStaged", "SizeOnDisk", "UpdateResult"))

zipfile.ZipFile(io.BytesIO(urllib.request.urlopen("https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip", timeout=60).read())).extractall(base)
print("prima:"); registro()
for giro in range(2):
    r = subprocess.run([str(base / "steamcmd.exe"), "+login", "anonymous", "+app_info_update", "1", "+quit"], capture_output=True, text=True, timeout=300); print("pronto", r.returncode, (r.stdout or "")[-300:])
print("dopo il primo avvio:"); registro()
print(sorted(os.listdir(base)))
esce = open(base / "esce.txt", "wb")
cmd = subprocess.Popen([str(base / "steamcmd.exe"), "+login", "anonymous", "+app_update", APP, "+quit"], stdout=esce, stderr=esce)
inizio, prima, diario, posto = time.time(), "", base / "logs/content_log.txt", 0
posto = diario.stat().st_size if diario.exists() else 0
ultimo = 0; fatto_registro = False
while time.time() - inizio < 90 and cmd.poll() is None:
    ora = f"{time.time()-inizio:6.1f}s"
    if (s := scheda(APP)) != prima: print(ora, "SCHEDA", s); prima = s
    if diario.exists():
        with open(diario, encoding="utf-8", errors="replace") as d:
            d.seek(posto); nuove = d.read(); posto = d.tell()
        for riga in nuove.splitlines():
            if re.search(r"AppID \d+|Client version|download rate|chunks for depot|Loaded|prealloc", riga): print(ora, "DIARIO", riga[:240])
    if time.time() - ultimo > 5:
        ultimo = time.time(); t0 = time.perf_counter(); logici = occupati = n = 0
        for b, _, ff in os.walk(base / f"steamapps/downloading/{APP}"):
            for x in ff:
                f = os.path.join(b, x)
                try: logici += os.path.getsize(f); occupati += occupa(f); n += 1
                except OSError: pass
        dice = re.findall(rb"progress: ([\d.]+) \((\d+) / (\d+)\)", (base / "esce.txt").read_bytes())
        print(ora, "CARTELLA", n, "file, logici", logici, "occupati", occupati, f"in {1000*(time.perf_counter()-t0):.0f} ms; steamcmd dice", dice[-1] if dice else None,
              [(os.path.basename(p), os.path.getsize(p)) for p in glob.glob(str(base / f"steamapps/downloading/state_{APP}_*.patch"))])
    if not fatto_registro and time.time() - inizio > 30:
        fatto_registro = True; print("mentre scarica:"); registro()
    time.sleep(0.25)
print("ancora vivo" if cmd.poll() is None else f"finito {cmd.returncode}")
subprocess.run(["taskkill", "/F", "/T", "/PID", str(cmd.pid)], capture_output=True); time.sleep(2)
print("dopo averlo chiuso di colpo:", scheda(APP)); registro()
