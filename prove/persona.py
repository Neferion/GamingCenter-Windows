"""Apre un programma come lo apre una persona: senza i diritti di amministratore.

Sulle macchine di GitHub tutto gira da amministratore, e certe cose lì funzionano e su un PC di casa no.
"""
import ctypes
import os
from ctypes import wintypes

a = ctypes.WinDLL("advapi32", use_last_error=True)
k = ctypes.WinDLL("kernel32", use_last_error=True)
P, D, H, B = ctypes.c_void_p, wintypes.DWORD, wintypes.HANDLE, wintypes.BOOL


class Sid(ctypes.Structure):
    _fields_ = [("sid", P), ("attributi", D)]


class Avvio(ctypes.Structure):
    _fields_ = [("cb", D), ("riservato", P), ("desktop", wintypes.LPWSTR), ("titolo", P)] + [(f"n{i}", D) for i in range(8)] \
        + [("mostra", wintypes.WORD), ("cb2", wintypes.WORD), ("riservato2", P), ("entra", H), ("esce", H), ("errori", H)]


class Nato(ctypes.Structure):
    _fields_ = [("processo", H), ("filo", H), ("pid", D), ("tid", D)]


for libreria, nome, *tipi in (
    (k, "GetCurrentProcess"), (k, "WaitForSingleObject", H, D), (k, "GetExitCodeProcess", H, P), (k, "TerminateProcess", H, D), (k, "CloseHandle", H),
    (a, "OpenProcessToken", H, D, P), (a, "CreateRestrictedToken", H, D, D, P, D, P, D, P, P), (a, "GetTokenInformation", H, D, P, D, P),
    (a, "SetTokenInformation", H, D, P, D), (a, "ConvertStringSidToSidW", wintypes.LPCWSTR, P), (a, "ConvertSidToStringSidW", P, P), (a, "GetLengthSid", P),
    (a, "ConvertStringSecurityDescriptorToSecurityDescriptorW", wintypes.LPCWSTR, D, P, P), (a, "GetSecurityDescriptorDacl", P, P, P, P),
    (a, "CreateProcessAsUserW", H, wintypes.LPCWSTR, wintypes.LPWSTR, P, P, B, D, P, wintypes.LPCWSTR, P, P),
):
    getattr(libreria, nome).argtypes = tipi
    getattr(libreria, nome).restype = H if nome == "GetCurrentProcess" else D if nome in ("WaitForSingleObject", "GetLengthSid") else B


def bene(esito):
    if not esito:
        raise ctypes.WinError(ctypes.get_last_error())


class Persona:
    """Quel poco di subprocess.Popen che serve qui."""

    def __init__(self, comando, ambiente=None, cartella=None):
        mio, suo, sid, chi = H(), H(), P(), ctypes.create_string_buffer(256)
        bene(a.OpenProcessToken(k.GetCurrentProcess(), 0x2 | 0x1 | 0x8 | 0x80 | 0x100, ctypes.byref(mio)))
        # 4 è LUA_TOKEN: lo stesso gettone ridotto che Windows dà a chi apre un programma senza «Esegui come amministratore»
        bene(a.CreateRestrictedToken(mio, 4, 0, None, 0, None, 0, None, ctypes.byref(suo)))
        bene(a.ConvertStringSidToSidW("S-1-16-8192", ctypes.byref(sid)))
        bene(a.SetTokenInformation(suo, 25, ctypes.byref(Sid(sid, 0x20)), ctypes.sizeof(Sid) + a.GetLengthSid(sid)))
        # Quello che crea dev'essere suo, non degli amministratori, altrimenti non lo può riaprire
        bene(a.GetTokenInformation(suo, 1, chi, 256, ctypes.byref(D())))
        utente, testo = Sid.from_buffer(chi).sid, wintypes.LPWSTR()
        bene(a.SetTokenInformation(suo, 4, ctypes.byref(P(utente)), ctypes.sizeof(P)))
        bene(a.ConvertSidToStringSidW(utente, ctypes.byref(testo)))
        descrizione, elenco = P(), P()
        bene(a.ConvertStringSecurityDescriptorToSecurityDescriptorW(f"D:(A;;GA;;;SY)(A;;GA;;;{testo.value})", 1, ctypes.byref(descrizione), None))
        bene(a.GetSecurityDescriptorDacl(descrizione, ctypes.byref(B()), ctypes.byref(elenco), ctypes.byref(B())))
        bene(a.SetTokenInformation(suo, 6, ctypes.byref(P(elenco.value)), ctypes.sizeof(P)))

        blocco = "".join(f"{n}={v}\0" for n, v in sorted((ambiente or os.environ).items(), key=lambda x: x[0].upper())) + "\0"
        avvio, nato = Avvio(cb=ctypes.sizeof(Avvio), desktop="winsta0\\default"), Nato()
        riga = ctypes.create_unicode_buffer(" ".join(f'"{c}"' for c in comando))
        bene(a.CreateProcessAsUserW(suo, None, riga, None, None, False, 0x400, ctypes.create_unicode_buffer(blocco), str(cartella) if cartella else None,
                                    ctypes.byref(avvio), ctypes.byref(nato)))
        self.pid, self.processo = nato.pid, nato.processo
        k.CloseHandle(nato.filo)

    def poll(self):
        codice = D()
        return None if k.WaitForSingleObject(self.processo, 0) else (k.GetExitCodeProcess(self.processo, ctypes.byref(codice)), codice.value)[1]

    def wait(self, secondi):
        if k.WaitForSingleObject(self.processo, int(secondi * 1000)):
            raise TimeoutError(f"dopo {secondi} secondi è ancora aperto")
        return self.poll()

    def kill(self):
        k.TerminateProcess(self.processo, 1)
