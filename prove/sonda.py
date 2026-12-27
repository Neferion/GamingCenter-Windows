"""Chiede a Windows il servizio di winget nei modi in cui lo si può chiedere, e scrive cosa risponde."""
import ctypes
import sys
import uuid
from ctypes import wintypes

ole = ctypes.WinDLL("ole32")
nomi = ctypes.WinDLL("wintypes")
stringhe = ctypes.WinDLL("combase")
P = ctypes.c_void_p


def guid(testo):
    return ctypes.create_string_buffer(uuid.UUID(testo).bytes_le, 16)


righe = []
ole.CoInitializeEx(None, 0)
righe.append(f"amministratore: {bool(ctypes.windll.shell32.IsUserAnAdmin())}")
for nome, iid in (("IUnknown", "00000000-0000-0000-c000-000000000046"), ("IInspectable", "af86e2e0-b12d-4c6a-9c5a-d7aa65101e90"), ("IPackageManager", "b375e3b9-f2e0-5c93-87a7-b67497f7e593")):
    p = P()
    hr = ole.CoCreateInstance(guid("c53a4f16-787e-42a4-b304-29effb4bf597"), None, 4, guid(iid), ctypes.byref(p))
    righe.append(f"CoCreateInstance {nome}: 0x{hr & 0xFFFFFFFF:08X}")
for nome in ("Microsoft.Management.Deployment.IPackageManager", "Windows.Foundation.IUriRuntimeClass"):
    h, dove, token = P(), P(), wintypes.DWORD()
    stringhe.WindowsCreateString(ctypes.c_wchar_p(nome), len(nome), ctypes.byref(h))
    hr = nomi.RoGetMetaDataFile(h, None, ctypes.byref(dove), None, ctypes.byref(token))
    stringhe.WindowsGetStringRawBuffer.restype = ctypes.c_wchar_p
    righe.append(f"RoGetMetaDataFile {nome}: 0x{hr & 0xFFFFFFFF:08X} {stringhe.WindowsGetStringRawBuffer(dove, None) if dove else ''}")
open(sys.argv[1], "w", encoding="utf-8").write("\n".join(righe))
