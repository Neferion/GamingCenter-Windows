using GamingCenter.Motore;
using Microsoft.Management.Deployment;
using Windows.Foundation;
using static GamingCenter.Motore.Lingua;

namespace GamingCenter.App;

/// <summary>
/// Winget, usato dalla sua interfaccia per i programmi e non dal prompt: niente testo da interpretare, quindi funziona
/// uguale con Windows in qualunque lingua, e dice a che punto è mentre scarica. Il motore è quello di Microsoft ma sta
/// dentro questo programma (vedi App.csproj), quindi non importa se su Windows winget c'è, è vecchio o è rotto.
/// </summary>
internal sealed class PacchettiWinget(Diario diario) : IWinget
{
    private const string Nome = "GamingCenter";
    private const uint SenzaQuelloChePrimaServe = 0x8A150110;

    // Mentre installa si può leggere: chi aspetta un download non deve fermare il resto
    private readonly SemaphoreSlim letture = new(1, 1);
    private readonly SemaphoreSlim lavori = new(1, 1);
    private readonly Lock presentato = new();
    private bool fatto;
    private PackageManager? gestore;

    public async Task<IReadOnlyDictionary<string, Pacchetto>> Stato(IReadOnlyCollection<string> numeri, CancellationToken stop) =>
        await Proteggi(letture, async () =>
        {
            var trovati = await Cerca(Gestore(), numeri, stop);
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
            return (IReadOnlyDictionary<string, Pacchetto>)stati;
        });

    public async Task<bool> Metti(string numero, bool aggiorna, string? cartella, IProgress<Passo> passi, CancellationToken stop) =>
        await Proteggi(lavori, async () =>
        {
            var rimaste = Sgombra(numero);
            var gestore = Gestore();
            var pacchetto = await Uno(gestore, numero, stop);
            var scelte = Scelte();
            if (cartella is not null && !aggiorna)
            {
                scelte.PreferredInstallLocation = Environment.ExpandEnvironmentVariables(cartella);
            }
            var esito = await Fai(gestore, pacchetto, aggiorna, scelte, passi, stop);
            var riavvio = false;
            if (Codice(esito) == SenzaQuelloChePrimaServe && await Servono(gestore, numero, rimaste, stop) is { Count: > 0 } servono)
            {
                // Il motore di Microsoft scarica bene anche quello che serve prima, come .NET, ma poi non riesce ad aprirlo: il file lo tiene
                // occupato lui (github.com/microsoft/winget-cli, 6695). Installato per conto suo invece va, e poi si riprova
                foreach (var prima in servono)
                {
                    diario.Scrivi("winget", $"{numero}: prima serve {prima.Id}");
                    var suoi = new Subito<Passo>(p => passi.Report(p with { Prima = prima.Name }));
                    riavvio |= Bene(prima.Id, await Fai(gestore, prima, false, Scelte(), suoi, stop), Dico($"Gli serve {prima.Name}, che non si è installato. "), stop);
                }
                scelte.SkipDependencies = true;
                esito = await Fai(gestore, pacchetto, aggiorna, scelte, passi, stop);
            }
            return Bene(numero, esito, Detto.Nome(""), stop) || riavvio;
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
                ? Dico($"La disinstallazione si è fermata con l'errore {esito.UninstallerErrorCode}. Riprova dalle Impostazioni di Windows, in App installate.")
                : Perche(esito.Status.ToString(), codice, 0));
        });

    // --- Dentro ---

    private static InstallOptions Scelte() => new() { PackageInstallMode = PackageInstallMode.Silent, AcceptPackageAgreements = true };

    private static Task<InstallResult> Fai(PackageManager gestore, CatalogPackage pacchetto, bool aggiorna, InstallOptions scelte, IProgress<Passo> passi, CancellationToken stop) =>
        Segui(aggiorna ? gestore.UpgradePackageAsync(pacchetto, scelte) : gestore.InstallPackageAsync(pacchetto, scelte), p => passi.Report(p.State switch
        {
            PackageInstallProgressState.Queued => new Passo(Fase.Attesa),
            PackageInstallProgressState.Downloading => new Passo(Fase.Scarico, (long)p.BytesDownloaded, (long)p.BytesRequired),
            _ => new Passo(Fase.Installo),
        }), stop);

    /// <summary>Vero se per finire va riavviato il PC. Se è andata male dice perché.</summary>
    private bool Bene(string numero, InstallResult esito, Detto premessa, CancellationToken stop)
    {
        if (esito.Status == InstallResultStatus.Ok)
        {
            return esito.RebootRequired;
        }
        diario.Scrivi("winget", $"{numero}: {esito.Status}, 0x{Codice(esito):X8}, installatore {esito.InstallerErrorCode}");
        stop.ThrowIfCancellationRequested();
        throw new Problema(premessa + Perche(esito.Status.ToString(), (int)Codice(esito), esito.InstallerErrorCode));
    }

    private static uint Codice(InstallResult esito) => (uint)(esito.ExtendedErrorCode?.HResult ?? 0);

    /// <summary>
    /// Toglie quello che i lavori di prima hanno scaricato e lasciato lì, e dice cosa è rimasto. Il programma stesso non lo tocca:
    /// se l'altra volta non è finito, non si scarica di nuovo. E nemmeno i diari del motore, che sono file.
    /// </summary>
    private static string[] Sgombra(string numero)
    {
        foreach (var vecchia in Scaricati().Where(c => !Suo(c, numero)))
        {
            try
            {
                Directory.Delete(vecchia, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Qualcuno la sta ancora usando
            }
        }
        return Scaricati();
    }

    /// <summary>
    /// Quello che il motore ha appena scaricato oltre al programma, nell'ordine in cui serve. Non lo dice, ma ogni pacchetto ha una cartella
    /// che si chiama come lui e la sua versione: Microsoft.DotNet.DesktopRuntime.8.8.0.34. Quelle che c'erano già sono di altri lavori.
    /// </summary>
    private async Task<List<CatalogPackage>> Servono(PackageManager gestore, string numero, string[] rimaste, CancellationToken stop)
    {
        var servono = new List<CatalogPackage>();
        foreach (var cartella in Scaricati().Except(rimaste).Where(c => !Suo(c, numero)).OrderBy(Directory.GetCreationTimeUtc))
        {
            // Dove finisce il nome e comincia la versione lo sa il catalogo: vale il nome più lungo che esiste
            var pezzi = Path.GetFileName(cartella).Split('.');
            var nomi = Enumerable.Range(2, pezzi.Length - 2).Select(quanti => string.Join('.', pezzi.Take(quanti))).ToList();
            if ((await Cerca(gestore, nomi, stop)).MaxBy(p => p.Id.Length) is { } suo)
            {
                servono.Add(suo);
            }
        }
        return servono;
    }

    private static bool Suo(string cartella, string numero) => Path.GetFileName(cartella).StartsWith(numero + ".", StringComparison.OrdinalIgnoreCase);

    /// <summary>Le cartelle dei pacchetti: chi lo fa, come si chiama, la versione. Lì accanto il motore ne tiene anche altre, sue.</summary>
    private static string[] Scaricati()
    {
        var dove = Path.Combine(Path.GetTempPath(), "WinGet", Nome);
        return Directory.Exists(dove) ? [.. Directory.GetDirectories(dove).Where(c => Path.GetFileName(c).Count(x => x == '.') > 1)] : [];
    }

    /// <summary>Dopo un errore se ne fa uno nuovo.</summary>
    private PackageManager Gestore()
    {
        lock (presentato)
        {
            if (gestore is null && !fatto)
            {
                // Si dice una volta sola, prima di tutto il resto: chi siamo, e che il nostro catalogo sta in una cartella nostra
                var modi = new PackageManagerSettings();
                modi.SetCallerIdentifier(Nome);
                modi.SetStateIdentifier(Nome);
                fatto = true;
            }
            return gestore ??= new PackageManager();
        }
    }

    private async Task<CatalogPackage> Uno(PackageManager gestore, string numero, CancellationToken stop) =>
        (await Cerca(gestore, [numero], stop)).FirstOrDefault() ?? throw new Problema("Winget non trova più questo programma. Scaricalo dal suo sito.");

    private async Task<List<CatalogPackage>> Cerca(PackageManager gestore, IReadOnlyCollection<string> numeri, CancellationToken stop)
    {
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

    /// <summary>Quello che va storto diventa una frase. La causa, con il suo codice, resta nel diario.</summary>
    private async Task<T> Proteggi<T>(SemaphoreSlim turno, Func<Task<T>> cosa)
    {
        await turno.WaitAsync();
        try
        {
            return await cosa();
        }
        catch (Exception e) when (e is not (Problema or OperationCanceledException))
        {
            gestore = null;
            throw new Problema((uint)e.HResult is 0x8A15003A
                ? Dico("Le regole di chi gestisce questo PC non permettono di usare winget.")
                : Dico($"Winget si è fermato con l'errore 0x{e.HResult:X8}. Riprova. Se succede ancora, i dettagli sono nel diario: lo apri dalle Impostazioni."), e);
        }
        finally
        {
            turno.Release();
        }
    }

    private static string? Versione(string testo) => testo is "" or "Unknown" ? null : testo;

    private static Detto Perche(string stato, int codice, uint installatore) => (uint)codice switch
    {
        0x8A150008 or 0x8A150086 or 0x80072EE7 or 0x80072EFD or 0x8A150107 => Dico("Il download non è riuscito. Controlla la connessione e riprova."),
        0x80190194 or 0x8A15002E => Dico("Chi pubblica il programma ha spostato il file, e il catalogo di winget non lo sa ancora. Scaricalo dal suo sito."),
        0x8A150011 => Dico("Il file scaricato non è quello che winget si aspettava, quindi non l'ho installato. Riprova fra qualche ora, o scaricalo dal suo sito."),
        0x8A15002D => Dico("Windows ha giudicato il file poco sicuro, quindi non l'ho installato."),
        0x8A15002B or 0x8A15004F => Dico("È già all'ultima versione."),
        0x8A15008E => Dico("La versione nuova si installa in un altro modo: disinstalla quella che hai e poi installala da qui."),
        0x8A150010 or 0x8A150113 => Dico("Non c'è una versione adatta a questo PC."),
        0x8A150101 or 0x8A150103 or 0x8A150111 => Dico("Il programma è aperto. Chiudilo, anche dalla sua icona vicino all'orologio, e riprova."),
        0x8A150102 or 0x80070652 => Dico("Windows sta già installando qualcos'altro. Aspetta che finisca e riprova."),
        0x8A150105 or 0x80070070 => Dico("Non c'è abbastanza spazio sul disco."),
        SenzaQuelloChePrimaServe => Dico("Non sono riuscito a installare quello che gli serve per funzionare. Riavvia il PC e riprova, oppure scaricalo dal suo sito."),
        0x8A15010A => Dico("Prima bisogna riavviare il PC."),
        0x8A15010B => Dico("Il PC si sta riavviando per finire l'installazione."),
        0x8A15010C or 0x800704C7 => Dico("L'installazione è stata annullata."),
        0x8A15010D or 0x8A150061 => Dico("È già installato."),
        0x8A15010E => Dico("Ne hai già una versione più nuova."),
        0x8A15003A or 0x8A15010F => Dico("Le regole di chi gestisce questo PC non permettono di installarlo."),
        _ when installatore != 0 => Dico($"Il suo programma di installazione si è fermato con l'errore {installatore}. Riavvia il PC e riprova, oppure scaricalo dal suo sito."),
        _ => Dico($"Winget si è fermato ({stato}, 0x{codice:X8}). Riprova, oppure scarica il programma dal suo sito."),
    };
}
