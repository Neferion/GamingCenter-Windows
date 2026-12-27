using GamingCenter.Motore;

namespace GamingCenter.App;

internal static class Program
{
    private const string Nome = "GamingCenter.Neferion";

    /// <summary>Dove stanno impostazioni, copertine e diario.</summary>
    public static readonly string Cartella = Environment.GetEnvironmentVariable("GC_CARTELLA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GamingCenter");

    [STAThread]
    private static void Main()
    {
        // Se il Gaming Center è già aperto si porta avanti quello, invece di aprirne un altro
        using var campanello = new EventWaitHandle(false, EventResetMode.AutoReset, Nome, out var primo);
        if (!primo)
        {
            Win32.AllowSetForegroundWindow(Win32.ASFW_ANY);
            campanello.Set();
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var diario = new Diario(Path.Combine(Cartella, "diario.txt"));
        diario.Scrivi("avvio", $"Gaming Center {Centro.Versione}, {Environment.OSVersion.VersionString}");
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => diario.Scrivi("finestra", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => diario.Scrivi("programma", e.ExceptionObject as Exception ?? new InvalidOperationException("errore sconosciuto"));

        using var finestra = new Finestra(diario);
        var ascolto = ThreadPool.RegisterWaitForSingleObject(campanello, (_, _) => finestra.VieniAvanti(), null, Timeout.Infinite, executeOnlyOnce: false);
        Application.Run(finestra);
        ascolto.Unregister(null);
    }
}
