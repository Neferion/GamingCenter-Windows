using System.Runtime.InteropServices;

namespace GamingCenter.App;

/// <summary>Le poche cose di Windows che .NET non offre già pronte.</summary>
internal static partial class Win32
{
    public const int WM_NCCALCSIZE = 0x0083;
    public const int WM_NCACTIVATE = 0x0086;
    public const int WM_SYSCOMMAND = 0x0112;
    public const int SC_MINIMIZE = 0xF020;
    public const int SM_CYSIZEFRAME = 33;
    public const int SM_CXPADDEDBORDER = 92;
    public const int SW_SHOWNOACTIVATE = 4;
    public const int SW_RESTORE = 9;
    public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWA_BORDER_COLOR = 34;
    public const int DWMWA_CAPTION_COLOR = 35;
    public const int ASFW_ANY = -1;

    [StructLayout(LayoutKind.Sequential)]
    public struct Riquadro
    {
        public int Sinistra, Sopra, Destra, Sotto;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct Schermo
    {
        public int Misura;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Nome;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Scheda;
        public int Stato;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Chiave;
    }

    [LibraryImport("user32.dll")]
    public static partial int GetSystemMetricsForDpi(int quale, uint dpi);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShowWindow(nint finestra, int come);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsZoomed(nint finestra);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AllowSetForegroundWindow(int processo);

    /// <summary>Una delle cartelle che Windows conosce per numero, anche se la persona l'ha spostata. Potrebbe non esserci ancora.</summary>
    public static string Cartella(Guid quale)
    {
        const uint senzaGuardare = 0x4000;
        var bene = SHGetKnownFolderPath(in quale, senzaGuardare, 0, out var percorso) == 0;
        var testo = bene ? Marshal.PtrToStringUni(percorso) : null;
        Marshal.FreeCoTaskMem(percorso);
        return testo ?? "";
    }

    /// <summary>Apre la cartella di un file in Esplora file, con il file già scelto. Se è già aperta usa quella.</summary>
    public static bool MostraFile(string file)
    {
        if (SHParseDisplayName(file, 0, out var voce, 0, out _) != 0)
        {
            return false;
        }
        var bene = SHOpenFolderAndSelectItems(voce, 0, 0, 0) >= 0;
        Marshal.FreeCoTaskMem(voce);
        return bene;
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHParseDisplayName(string nome, nint contesto, out nint voce, uint chiesti, out uint attributi);

    [LibraryImport("shell32.dll")]
    private static partial int SHOpenFolderAndSelectItems(nint cartella, uint quante, nint voci, uint come);

    [LibraryImport("shell32.dll")]
    private static partial int SHGetKnownFolderPath(in Guid quale, uint come, nint chi, out nint percorso);

    /// <summary>Lo stesso nome che ha il collegamento nel menu Start: così nella barra delle applicazioni sono una cosa sola.</summary>
    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int SetCurrentProcessExplicitAppUserModelID(string nome);

    [LibraryImport("dwmapi.dll")]
    public static partial int DwmSetWindowAttribute(nint finestra, int quale, ref int valore, int misura);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetPhysicallyInstalledSystemMemory(out ulong kilobyte);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EnumDisplayDevicesW(string? scheda, uint numero, ref Schermo schermo, uint come);
}
