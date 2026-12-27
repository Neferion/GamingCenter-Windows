using System.Diagnostics;
using GamingCenter.Motore;

namespace GamingCenter.App;

internal static class Program
{
    private const string Nome = "GamingCenter.Neferion";
    private static readonly TimeSpan Pazienza = TimeSpan.FromSeconds(20);

    /// <summary>Dove stanno impostazioni, copertine e diario.</summary>
    public static readonly string Cartella = Environment.GetEnvironmentVariable("GC_CARTELLA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GamingCenter");

    private static string FileAperto => Path.Combine(Cartella, "aperto.json");

    /// <summary>Chi è aperto adesso.</summary>
    private sealed record Aperto(string Versione, int Processo);

    [STAThread]
    private static void Main()
    {
        // Se il Gaming Center è già aperto si porta avanti quello, invece di aprirne un altro
        using var campanello = new EventWaitHandle(false, EventResetMode.AutoReset, Nome, out var primo);
        using var cambio = new EventWaitHandle(false, EventResetMode.AutoReset, Nome + ".cambio");
        if (!primo && !Subentra(cambio))
        {
            Win32.AllowSetForegroundWindow(Win32.ASFW_ANY);
            campanello.Set();
            return;
        }

        _ = Win32.SetCurrentProcessExplicitAppUserModelID(Notifiche.Id);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var diario = new Diario(Path.Combine(Cartella, "diario.txt"));
        diario.Scrivi("avvio", $"Gaming Center {Centro.Versione}, {Environment.OSVersion.VersionString}");
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => diario.Scrivi("finestra", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => diario.Scrivi("programma", e.ExceptionObject as Exception ?? new InvalidOperationException("errore sconosciuto"));

        Dati.Scrivi(FileAperto, new Aperto(Centro.Versione, Environment.ProcessId));
        using var finestra = new Finestra(diario);
        var ascolti = new[]
        {
            ThreadPool.RegisterWaitForSingleObject(campanello, (_, _) => finestra.VieniAvanti(), null, Timeout.Infinite, executeOnlyOnce: false),
            ThreadPool.RegisterWaitForSingleObject(cambio, (_, _) => finestra.FaiPosto(), null, Timeout.Infinite, executeOnlyOnce: false),
        };
        Application.Run(finestra);
        foreach (var ascolto in ascolti)
        {
            ascolto.Unregister(null);
        }
    }

    /// <summary>
    /// Quello aperto può essere una versione di prima, rimasta in background: chi ha appena scaricato la nuova vuole vedere la nuova.
    /// Le si chiede il posto e si aspetta che esca.
    /// </summary>
    private static bool Subentra(EventWaitHandle cambio)
    {
        if (Dati.Leggi<Aperto>(FileAperto) is not { } aperto || !Version.TryParse(aperto.Versione, out var sua) || sua >= Version.Parse(Centro.Versione))
        {
            return false;
        }
        try
        {
            using var processo = Process.GetProcessById(aperto.Processo);
            cambio.Set();
            return processo.WaitForExit(Pazienza);
        }
        catch (ArgumentException)
        {
            // Non c'è più
            return false;
        }
    }
}
