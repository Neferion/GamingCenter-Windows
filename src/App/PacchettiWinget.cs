using System.Runtime.InteropServices;
using GamingCenter.Motore;
using Microsoft.Management.Deployment;
using Windows.Foundation;

namespace GamingCenter.App;

/// <summary>
/// Winget, usato dalla sua interfaccia per i programmi e non dal prompt: niente testo da interpretare, quindi funziona
/// uguale con Windows in qualunque lingua, e dice a che punto è mentre scarica.
/// </summary>
internal sealed class PacchettiWinget(Diario diario) : IWinget
{
    // Mentre installa si può leggere: chi aspetta un download non deve fermare il resto
    private readonly SemaphoreSlim letture = new(1, 1);
    private readonly SemaphoreSlim lavori = new(1, 1);
    private PackageManager? gestore;

    public async Task<IReadOnlyDictionary<string, Pacchetto>> Stato(IReadOnlyCollection<string> numeri, CancellationToken stop) =>
        await Proteggi(letture, async () =>
        {
            var trovati = await Cerca(Gestore(), numeri, stop);
            var inizio = System.Diagnostics.Stopwatch.StartNew();
            var stati = new Dictionary<string, Pacchetto>(StringComparer.OrdinalIgnoreCase);
            foreach (var pacchetto in trovati)
            {
                if (pacchetto.InstalledVersion is { } installata)
                {
                    // Di una versione sconosciuta winget dice sempre che è da aggiornare: anche il suo «upgrade» le lascia fuori
                    var versione = Versione(installata.Version);
                    stati[pacchetto.Id] = new Pacchetto(versione, pacchetto.DefaultInstallVersion?.Version, versione is not null && pacchetto.IsUpdateAvailable);
                }
            }
            diario.Scrivi("winget", $"MISURA lettura di {numeri.Count}: {inizio.Elapsed.TotalSeconds:0.00}");
            return (IReadOnlyDictionary<string, Pacchetto>)stati;
        });

    public async Task<bool> Metti(string numero, bool aggiorna, string? cartella, IProgress<Passo> passi, CancellationToken stop) =>
        await Proteggi(lavori, async () =>
        {
            var gestore = Gestore();
            var pacchetto = await Uno(gestore, numero, stop);
            var scelte = new InstallOptions
            {
                PackageInstallMode = PackageInstallMode.Silent,
                AcceptPackageAgreements = true,
            };
            if (cartella is not null && !aggiorna)
            {
                scelte.PreferredInstallLocation = Environment.ExpandEnvironmentVariables(cartella);
            }
            var lavoro = aggiorna ? gestore.UpgradePackageAsync(pacchetto, scelte) : gestore.InstallPackageAsync(pacchetto, scelte);
            var esito = await Segui(lavoro, p => passi.Report(p.State switch
            {
                PackageInstallProgressState.Queued => new Passo(Fase.Attesa),
                PackageInstallProgressState.Downloading => new Passo(Fase.Scarico, (long)p.BytesDownloaded, (long)p.BytesRequired),
                _ => new Passo(Fase.Installo),
            }), stop);
            if (esito.Status == InstallResultStatus.Ok)
            {
                return esito.RebootRequired;
            }
            var codice = esito.ExtendedErrorCode?.HResult ?? 0;
            diario.Scrivi("winget", $"{numero}: {esito.Status}, 0x{codice:X8}, installatore {esito.InstallerErrorCode}");
            stop.ThrowIfCancellationRequested();
            throw new Problema(Perche(esito.Status.ToString(), codice, esito.InstallerErrorCode));
        });

    public async Task<bool> Togli(string numero, IProgress<Passo> passi, CancellationToken stop) =>
        await Proteggi(lavori, async () =>
        {
            var gestore = Gestore();
            var pacchetto = await Uno(gestore, numero, stop);
            passi.Report(new Passo(Fase.Tolgo));
            var esito = await Segui(gestore.UninstallPackageAsync(pacchetto, new UninstallOptions { PackageUninstallMode = PackageUninstallMode.Silent }), _ => { }, stop);
            if (esito.Status == UninstallResultStatus.Ok)
            {
                return esito.RebootRequired;
            }
            var codice = esito.ExtendedErrorCode?.HResult ?? 0;
            diario.Scrivi("winget", $"{numero}: {esito.Status}, 0x{codice:X8}, disinstallatore {esito.UninstallerErrorCode}");
            throw new Problema(esito.UninstallerErrorCode != 0
                ? $"Il programma non si è lasciato togliere: errore {esito.UninstallerErrorCode}. Riprova dalle Impostazioni di Windows, in App installate."
                : Perche(esito.Status.ToString(), codice, 0));
        });

    // --- Dentro ---

    /// <summary>Se il processo di winget si è chiuso, quello vecchio non vale più: dopo un errore se ne fa uno nuovo.</summary>
    private PackageManager Gestore() => gestore ??= new PackageManager();

    private async Task<CatalogPackage> Uno(PackageManager gestore, string numero, CancellationToken stop) =>
        (await Cerca(gestore, [numero], stop)).FirstOrDefault() ?? throw new Problema("Winget non trova più questo programma. Prendilo dal suo sito.");

    private async Task<List<CatalogPackage>> Cerca(PackageManager gestore, IReadOnlyCollection<string> numeri, CancellationToken stop)
    {
        var inizio = System.Diagnostics.Stopwatch.StartNew();
        // Il catalogo di Microsoft insieme a quello che c'è su questo PC, così ogni programma sa se è già installato
        var remoto = gestore.GetPredefinedPackageCatalog(PredefinedPackageCatalog.OpenWindowsCatalog);
        remoto.AcceptSourceAgreements = true;
        var insieme = new CreateCompositePackageCatalogOptions { CompositeSearchBehavior = CompositeSearchBehavior.RemotePackagesFromAllCatalogs };
        insieme.Catalogs.Add(remoto);
        var collegamento = await gestore.CreateCompositePackageCatalog(insieme).ConnectAsync().AsTask(stop);
        if (collegamento.Status != ConnectResultStatus.Ok)
        {
            diario.Scrivi("winget", $"Collegamento: {collegamento.Status}, 0x{collegamento.ExtendedErrorCode?.HResult ?? 0:X8}");
            throw new Problema("Winget non riesce ad aprire il catalogo dei programmi. Controlla la connessione e riprova.");
        }
        var collegato = inizio.Elapsed;
        var domanda = new FindPackagesOptions();
        foreach (var numero in numeri)
        {
            domanda.Selectors.Add(new PackageMatchFilter { Field = PackageMatchField.Id, Option = PackageFieldMatchOption.EqualsCaseInsensitive, Value = numero });
        }
        var risposta = await collegamento.PackageCatalog.FindPackagesAsync(domanda).AsTask(stop);
        if (risposta.Status != FindPackagesResultStatus.Ok)
        {
            diario.Scrivi("winget", $"Ricerca: {risposta.Status}");
            throw new Problema("Winget non riesce a leggere il catalogo dei programmi. Riprova fra poco.");
        }
        diario.Scrivi("winget", $"MISURA collegamento {collegato.TotalSeconds:0.00}, ricerca di {numeri.Count} {(inizio.Elapsed - collegato).TotalSeconds:0.00}");
        var trovati = new List<CatalogPackage>();
        for (var i = 0; i < risposta.Matches.Count; i++)
        {
            trovati.Add(risposta.Matches[i].CatalogPackage);
        }
        return trovati;
    }

    private static async Task<T> Segui<T, P>(IAsyncOperationWithProgress<T, P> lavoro, Action<P> avanza, CancellationToken stop)
    {
        lavoro.Progress = (_, passo) => avanza(passo);
        return await lavoro.AsTask(stop);
    }

    /// <summary>Winget sta in un processo a parte, che può mancare, essere vecchio o chiudersi: qui gli errori diventano parole.</summary>
    private async Task<T> Proteggi<T>(SemaphoreSlim turno, Func<Task<T>> cosa)
    {
        await turno.WaitAsync();
        try
        {
            return await cosa();
        }
        catch (Exception e) when (e is COMException or InvalidCastException or TypeInitializationException or FileNotFoundException or NotImplementedException)
        {
            gestore = null;
            throw new Problema((uint)e.HResult is 0x80040154 or 0x80070002 or 0x8007007E
                ? "Su questo PC manca winget. Arriva con «Programma di installazione app», gratis nel Microsoft Store: installalo e riprova."
                : $"Winget non risponde (0x{e.HResult:X8}). Aggiorna «Programma di installazione app» dal Microsoft Store e riprova.", e);
        }
        finally
        {
            turno.Release();
        }
    }

    private static string? Versione(string testo) => testo is "" or "Unknown" ? null : testo;

    private static string Perche(string stato, int codice, uint installatore) => (uint)codice switch
    {
        0x8A150008 or 0x8A150086 or 0x80072EE7 or 0x80072EFD or 0x8A150107 => "Il download non è riuscito. Controlla la connessione e riprova.",
        0x80190194 or 0x8A15002E => "Chi lo fa ha spostato il file, e il catalogo di winget non lo sa ancora. Prendilo dal suo sito.",
        0x8A150011 => "Il file scaricato non è quello che winget si aspettava, quindi non l'ho installato. Riprova fra qualche ora, o prendilo dal suo sito.",
        0x8A15002D => "Windows ha giudicato il file poco sicuro, quindi non l'ho installato.",
        0x8A15002B or 0x8A15004F => "È già all'ultima versione.",
        0x8A15008E => "La versione nuova si installa in un altro modo: disinstalla quella che hai e poi installala da qui.",
        0x8A150010 or 0x8A150113 => "Non c'è una versione adatta a questo PC.",
        0x8A150101 or 0x8A150103 or 0x8A150111 => "Il programma è aperto. Chiudilo, anche vicino all'orologio, e riprova.",
        0x8A150102 or 0x80070652 => "Windows sta già installando qualcos'altro. Aspetta che finisca e riprova.",
        0x8A150105 or 0x80070070 => "Non c'è abbastanza spazio sul disco.",
        0x8A15010A => "Prima va riavviato il PC.",
        0x8A15010B => "Il PC si sta riavviando per finire l'installazione.",
        0x8A15010C or 0x800704C7 => "L'installazione è stata annullata.",
        0x8A15010D or 0x8A150061 => "È già installato.",
        0x8A15010E => "Ne hai già una versione più nuova.",
        0x8A15003A or 0x8A15010F => "Le regole di chi gestisce questo PC non permettono di installarlo.",
        _ when installatore != 0 => $"Il suo programma di installazione si è fermato con l'errore {installatore}. Riavvia il PC e riprova, oppure prendilo dal suo sito.",
        _ => $"Winget si è fermato ({stato}, 0x{codice:X8}). Riprova, oppure prendilo dal suo sito.",
    };
}
