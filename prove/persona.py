"""Apre un programma come lo apre una persona: con un doppio clic, senza i diritti di amministratore.

Sulle macchine di GitHub tutto gira da amministratore, e certe cose lì funzionano e su un PC di casa no. Il desktop però è di una
persona normale, quindi si prende in prestito il gettone di explorer.
"""
import ctypes
import os
from ctypes import wintypes

a = ctypes.WinDLL("advapi32", use_last_error=True)
k = ctypes.WinDLL("kernel32", use_last_error=True)
u = ctypes.WinDLL("user32", use_last_error=True)
P, D, H, B = ctypes.c_void_p, wintypes.DWORD, wintypes.HANDLE, wintypes.BOOL


class Avvio(ctypes.Structure):
    _fields_ = [("cb", D), ("riservato", P), ("desktop", wintypes.LPWSTR), ("titolo", P)] + [(f"n{i}", D) for i in range(8)] \
        + [("mostra", wintypes.WORD), ("cb2", wintypes.WORD), ("riservato2", P), ("entra", H), ("esce", H), ("errori", H)]


class Nato(ctypes.Structure):
    _fields_ = [("processo", H), ("filo", H), ("pid", D), ("tid", D)]


for libreria, nome, torna, *tipi in (
    (u, "GetShellWindow", H), (u, "GetWindowThreadProcessId", D, H, P),
    (k, "OpenProcess", H, D, B, D), (k, "WaitForSingleObject", D, H, D), (k, "GetExitCodeProcess", B, H, P), (k, "TerminateProcess", B, H, D), (k, "CloseHandle", B, H),
    (a, "OpenProcessToken", B, H, D, P), (a, "DuplicateTokenEx", B, H, D, P, D, D, P),
    (a, "CreateProcessWithTokenW", B, H, D, wintypes.LPCWSTR, wintypes.LPWSTR, D, P, wintypes.LPCWSTR, P, P),
):
    getattr(libreria, nome).argtypes, getattr(libreria, nome).restype = tipi, torna


def bene(esito):
    if not esito:
        raise ctypes.WinError(ctypes.get_last_error())
    return esito


class Persona:
    """Quel poco di subprocess.Popen che serve qui."""

    def __init__(self, comando, ambiente=None, cartella=None):
        pid, suo, copia = D(), H(), H()
        u.GetWindowThreadProcessId(bene(u.GetShellWindow()), ctypes.byref(pid))
        explorer = bene(k.OpenProcess(0x1000, False, pid.value))
        bene(a.OpenProcessToken(explorer, 0x2 | 0x8, ctypes.byref(suo)))
        bene(a.DuplicateTokenEx(suo, 0x1 | 0x2 | 0x8 | 0x80 | 0x100, None, 2, 1, ctypes.byref(copia)))
        blocco = "".join(f"{n}={v}\0" for n, v in sorted((ambiente or os.environ).items(), key=lambda x: x[0].upper())) + "\0"
        avvio, nato = Avvio(cb=ctypes.sizeof(Avvio), desktop="winsta0\\default"), Nato()
        riga = ctypes.create_unicode_buffer(" ".join(f'"{c}"' for c in comando))
        bene(a.CreateProcessWithTokenW(copia, 0, None, riga, 0x400, ctypes.create_unicode_buffer(blocco), str(cartella) if cartella else None,
                                       ctypes.byref(avvio), ctypes.byref(nato)))
        self.pid, self.processo = nato.pid, nato.processo
        for h in (nato.filo, copia, suo, explorer):
            k.CloseHandle(h)

    def poll(self):
        codice = D()
        return None if k.WaitForSingleObject(self.processo, 0) else (k.GetExitCodeProcess(self.processo, ctypes.byref(codice)), codice.value)[1]

    def wait(self, secondi):
        if k.WaitForSingleObject(self.processo, int(secondi * 1000)):
            raise TimeoutError(f"dopo {secondi} secondi è ancora aperto")
        return self.poll()

    def kill(self):
        k.TerminateProcess(self.processo, 1)
