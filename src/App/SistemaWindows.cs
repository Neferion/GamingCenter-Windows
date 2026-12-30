using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using GamingCenter.Motore;
using Microsoft.Win32;

namespace GamingCenter.App;

/// <summary>Il Windows vero: registro, menu Start, icone e programmi da aprire.</summary>
internal sealed class SistemaWindows : ISistema
{
    private const string ChiaveSteam = @"Software\Valve\Steam";

    // Gli unici tipi di indirizzo che il Gaming Center ha motivo di aprire
    private static readonly HashSet<string> Leciti = ["steam", "https", "ms-windows-store", "ms-settings"];

    private readonly Lock guarda = new();
    private (Pc Pc, long Quando)? pc;

    /// <summary>Riletto ogni pochi secondi, non a ogni domanda: il driver può cambiare mentre il programma è aperto.</summary>
    public Pc Pc
    {
        get
        {
            lock (guarda)
            {
                if (pc is not { } letto || Environment.TickCount64 - letto.Quando > 5000)
                {
                    pc = letto = (LeggiPc(), Environment.TickCount64);
                }
                return letto.Pc;
            }
        }
    }

    public string? CartellaSteam
    {
        get
        {
            // Per le prove si può indicare una cartella finta
            if (Environment.GetEnvironmentVariable("GC_STEAM") is { Length: > 0 } finta)
            {
                return finta;
            }
            using var mia = Registry.CurrentUser.OpenSubKey(ChiaveSteam);
            using var tutti = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
            return new[] { mia?.GetValue("SteamPath") as string, tutti?.GetValue("InstallPath") as string }
                .OfType<string>().Select(c => c.Replace('/', '\\')).FirstOrDefault(c => System.IO.File.Exists(Path.Combine(c, "steam.exe")));
        }
    }

    public uint AccountSteam
    {
        get
        {
            using var chiave = Registry.CurrentUser.OpenSubKey(ChiaveSteam + @"\ActiveProcess");
            return (uint)(chiave?.GetValue("ActiveUser") as int? ?? 0);
        }
    }

    /// <summary>
    /// Steam scrive nel registro il numero del suo processo. Se il PC si spegne di colpo ci resta quello vecchio, quindi si guarda anche se c'è
    /// ancora e se è davvero lui.
    /// </summary>
    public bool SteamAperto
    {
        get
        {
            using var chiave = Registry.CurrentUser.OpenSubKey(ChiaveSteam + @"\ActiveProcess");
            if (chiave?.GetValue("pid") is not int numero || numero == 0)
            {
                return false;
            }
            try
            {
                using var processo = Process.GetProcessById(numero);
                return processo.ProcessName.StartsWith("steam", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
            {
                return false;
            }
        }
    }

    public int GiocoAcceso
    {
        get
        {
            using var chiave = Registry.CurrentUser.OpenSubKey(ChiaveSteam);
            return chiave?.GetValue("RunningAppID") as int? ?? 0;
        }
    }

    public IReadOnlyList<VoceMenu> MenuStart() => MenuDiAvvio.Voci();

    public byte[]? Icona(VoceMenu voce) => MenuDiAvvio.Icona(voce.Id);

    /// <summary>Lo apre Esplora file, come da un clic nel menu Start: così il programma non eredita niente da noi.</summary>
    public void Avvia(VoceMenu voce) => Parti(new ProcessStartInfo("explorer.exe", $"\"shell:AppsFolder\\{voce.Id}\""));

    /// <summary>
    /// I programmi senza installazione winget li tiene in una cartella sua, e li collega solo se Windows glielo permette.
    /// </summary>
    public string? Comando(string nome, string pacchetto)
    {
        var mia = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet");
        var tutti = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WinGet");
        foreach (var radice in new[] { mia, tutti })
        {
            var collegamento = Path.Combine(radice, "Links", nome + ".exe");
            if (System.IO.File.Exists(collegamento))
            {
                return collegamento;
            }
            try
            {
                foreach (var cartella in Directory.EnumerateDirectories(Path.Combine(radice, "Packages"), pacchetto + "_*"))
                {
                    if (Directory.EnumerateFiles(cartella, nome + "*.exe", SearchOption.AllDirectories).FirstOrDefault() is { } trovato)
                    {
                        return trovato;
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // La cartella non c'è: winget non ha mai installato niente così
            }
        }
        return null;
    }

    public string? File(string percorso) =>
        Environment.ExpandEnvironmentVariables(percorso) is var intero && System.IO.File.Exists(intero) ? intero : null;

    public void AvviaFile(string percorso) => Parti(new ProcessStartInfo(percorso) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(percorso) });

    public string? Versione(string nome)
    {
        const string app = @"Microsoft\Windows\CurrentVersion\Uninstall";
        foreach (var (radice, dove) in new[] { (Registry.LocalMachine, @"SOFTWARE\" + app), (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\" + app), (Registry.CurrentUser, @"SOFTWARE\" + app) })
        {
            using var elenco = radice.OpenSubKey(dove);
            foreach (var voce in elenco?.GetSubKeyNames() ?? [])
            {
                using var chiave = elenco!.OpenSubKey(voce);
                if (chiave?.GetValue("DisplayName") is string suo && suo.StartsWith(nome, StringComparison.OrdinalIgnoreCase))
                {
                    return chiave.GetValue("DisplayVersion") as string;
                }
            }
        }
        return null;
    }

    public void Apri(string indirizzo)
    {
        if (!Uri.TryCreate(indirizzo, UriKind.Absolute, out var dove) || !Leciti.Contains(dove.Scheme))
        {
            throw new Problema("Questo indirizzo non si può aprire da qui.");
        }
        Parti(new ProcessStartInfo(indirizzo) { UseShellExecute = true });
    }

    public void ApriCartella(string cartella) => Parti(new ProcessStartInfo("explorer.exe", $"\"{cartella}\""));

    public void Mostra(string file)
    {
        if (!Win32.MostraFile(file))
        {
            throw new Problema("Windows non riesce ad aprire la cartella.");
        }
    }

    /// <summary>Le domande le può fare solo la finestra: ci pensa lei a dire come.</summary>
    public Func<string, string?> Chiedi { get; set; } = _ => null;

    public string? ScegliCartella(string domanda) => Chiedi(domanda);

    public Cartelle Cartelle => new(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        Win32.Cartella(new Guid("4c5c32ff-bb9d-43b0-b5b4-2d72e54eaaa4")),
        Win32.Cartella(new Guid("edc0fe71-98d8-4f4a-b920-c8dc133cb165")),
        CartellaNvidia());

    public byte[]? Miniatura(string file, int larga) => Immagini.Miniatura(file, larga);

    public byte[]? Traduci(string file) => Immagini.DaHdr(file, 0);

    public byte[] Cifra(byte[] dati) => ProtectedData.Protect(dati, null, DataProtectionScope.CurrentUser);

    public byte[] Decifra(byte[] dati) => ProtectedData.Unprotect(dati, null, DataProtectionScope.CurrentUser);

    private static void Parti(ProcessStartInfo cosa)
    {
        try
        {
            using var _ = Process.Start(cosa);
        }
        catch (Win32Exception e)
        {
            throw new Problema("Windows non riesce ad aprirlo. Se è un gioco, controlla che Steam sia installato.", e);
        }
    }

    /// <summary>La cartella scelta nella NVIDIA App per foto e video, che la scrive nel registro lettera per lettera.</summary>
    private static string CartellaNvidia()
    {
        using var chiave = Registry.CurrentUser.OpenSubKey(@"Software\NVIDIA Corporation\Global\ShadowPlay\NVSPCAPS");
        return chiave?.GetValue("DefaultPathW") switch
        {
            byte[] lettere => Encoding.Unicode.GetString(lettere).TrimEnd('\0'),
            string testo => testo,
            _ => "",
        };
    }

    // --- Com'è fatto il PC ---

    private static Pc LeggiPc()
    {
        using var processore = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        using var windows = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        var (scheda, driver) = LeggiScheda();
        Win32.GetPhysicallyInstalledSystemMemory(out var memoria);
        var nome = windows?.GetValue("ProductName") as string ?? "Windows";
        // Nel registro Windows 11 dice ancora di essere il 10
        if (Environment.OSVersion.Version.Build >= 22000)
        {
            nome = nome.Replace("Windows 10", "Windows 11", StringComparison.Ordinal);
        }
        return new Pc(
            (processore?.GetValue("ProcessorNameString") as string)?.Trim() ?? "",
            scheda,
            driver,
            (int)Math.Round(memoria / 1024.0 / 1024.0),
            $"{nome} {windows?.GetValue("DisplayVersion") as string}".Trim());
    }

    // Quale scheda c'è si chiede una volta sola: in un portatile, a chiederlo, quella per giocare si sveglia
    private static readonly Lazy<string?> PerGiocare = new(Schede.PerGiocare);

    private static (string Nome, string Driver) LeggiScheda()
    {
        // Per le prove si può dire quale scheda c'è: "NVIDIA GeForce RTX 4090|610.47"
        if (Environment.GetEnvironmentVariable("GC_SCHEDA")?.Split('|') is [var finta, var suo])
        {
            return (finta, suo);
        }
        if (PerGiocare.Value is { } nome && DalRegistro(nome) is { } driver)
        {
            return (nome, driver);
        }
        return DagliSchermi();
    }

    /// <summary>Il driver di una scheda. Se il registro ne ricorda più d'una con lo stesso nome vale quello più nuovo: le altre erano in un altro posto.</summary>
    private static string? DalRegistro(string nome)
    {
        using var tutte = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        var meglio = (Versione: (Version?)null, Driver: (string?)null);
        foreach (var numero in (tutte?.GetSubKeyNames() ?? []).Where(n => n.All(char.IsAsciiDigit)))
        {
            using var chiave = tutte!.OpenSubKey(numero);
            if (chiave?.GetValue("DriverDesc") as string == nome && Version.TryParse(chiave.GetValue("DriverVersion") as string, out var versione) && !(versione <= meglio.Versione))
            {
                meglio = (versione, Driver(chiave, nome));
            }
        }
        return meglio.Driver;
    }

    /// <summary>Fra le schede con uno schermo attaccato, quella con più memoria. È il modo di riserva, se DXGI non risponde.</summary>
    private static (string Nome, string Driver) DagliSchermi()
    {
        var meglio = (Nome: "", Driver: "", Memoria: -1L);
        for (uint i = 0; ; i++)
        {
            var schermo = new Win32.Schermo { Misura = Marshal.SizeOf<Win32.Schermo>() };
            if (!Win32.EnumDisplayDevicesW(null, i, ref schermo, 0))
            {
                break;
            }
            const string macchina = @"\Registry\Machine\";
            if ((schermo.Stato & 1) == 0 || !schermo.Chiave.StartsWith(macchina, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            using var chiave = Registry.LocalMachine.OpenSubKey(schermo.Chiave[macchina.Length..]);
            var memoria = chiave?.GetValue("HardwareInformation.qwMemorySize") as long? ?? 0;
            if (memoria > meglio.Memoria)
            {
                meglio = (schermo.Scheda, Driver(chiave, schermo.Scheda), memoria);
            }
        }
        return (meglio.Nome, meglio.Driver);
    }

    private static string Driver(RegistryKey? chiave, string scheda)
    {
        var versione = chiave?.GetValue("DriverVersion") as string ?? "";
        var cifre = versione.Replace(".", "", StringComparison.Ordinal);
        // NVIDIA scrive 32.0.15.9186 per la 591.86: contano le ultime cinque cifre
        return scheda.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) && cifre.Length > 5
            ? $"{int.Parse(cifre[^5..^2], CultureInfo.InvariantCulture)}.{cifre[^2..]}"
            : chiave?.GetValue("RadeonSoftwareVersion") as string ?? versione;
    }
}
