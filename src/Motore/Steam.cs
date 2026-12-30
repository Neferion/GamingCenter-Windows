using System.Globalization;
using System.Text.RegularExpressions;

namespace GamingCenter.Motore;

public enum StatoGioco
{
    /// <summary>Nella libreria, ma non su questo PC.</summary>
    Assente,
    Pronto,

    /// <summary>Si può giocare, e c'è un aggiornamento che aspetta.</summary>
    DaAggiornare,

    /// <summary>Steam lo sta scaricando in questo momento.</summary>
    InArrivo,
    InPausa,

    /// <summary>Il download è cominciato o deve cominciare, ma adesso è fermo.</summary>
    InCoda,
}

/// <summary>Quando tocca a un download che non è ancora partito. Sono le sezioni della pagina Download di Steam.</summary>
public enum Turno
{
    /// <summary>Non c'è niente che aspetta, oppure Steam è chiuso e non si può sapere.</summary>
    Nessuno,

    /// <summary>«A seguire».</summary>
    InCoda,

    /// <summary>«Programmati»: Steam ha fissato un'ora, anche a giorni di distanza se al gioco non si gioca da un po'.</summary>
    Programmato,

    /// <summary>In Steam si è scelto di aggiornarlo solo quando lo si avvia. Un'ora Steam gliela scrive lo stesso, ma poi non la rispetta.</summary>
    AllAvvio,

    /// <summary>«Non programmati»: c'è, ma non parte da solo.</summary>
    Fuori,
}

/// <summary>
/// Un gioco che Steam ha su questo PC, letto dal suo appmanifest. Avanzamento c'è solo se è in pausa: mentre scarica, sul disco Steam non lo
/// scrive. Peso è quanto c'è da scaricare in tutto. Quando è l'ora fissata da Steam (secondi dal 1970), se è programmato.
/// </summary>
public sealed record Installato(int Id, string Nome, StatoGioco Stato, Turno Turno, long Quando, double? Avanzamento, long Peso, long Spazio, string Cartella, long Ultima);

/// <summary>Quanto e quando si è giocato: minuti in tutto, minuti nelle ultime due settimane, ultima volta (secondi dal 1970).</summary>
public sealed record Partite(int Minuti, int Recenti, long Ultima);

/// <summary>Chi usa Steam su questo PC. Numero è la cartella in userdata.</summary>
public sealed record Persona(uint Numero, string Nome);

public enum Immagine
{
    Copertina,
    Sfondo,
    Logo,
    Testata,
}

/// <summary>Quello che Steam scrive sul disco: librerie, giochi, partite e immagini. Si legge e basta.</summary>
public sealed partial class Steam(string cartella)
{
    // I pezzi di StateFlags che servono qui, con i nomi che Steam gli dà
    internal const long Uninstalled = 1;
    internal const long UpdateRequired = 2;
    internal const long FullyInstalled = 4;
    internal const long UpdateQueued = 8;
    internal const long SharedOnly = 64;
    internal const long UpdateRunning = 256;
    internal const long UpdatePaused = 512;
    internal const long UpdateStarted = 1024;

    // Pezzi che Steam installa per conto suo, e che non sono giochi
    private static readonly HashSet<int> NonGiochi = [228980, 250820, 1070560, 1391110, 1628350];

    private const long ZeroDegliAccount = 76561197960265728;

    private static readonly string[] DellAggiornamento =
        ["buildid", "TargetBuildID", "ScheduledAutoUpdate", "AutoUpdateBehavior", "BytesToDownload", "BytesDownloaded"];

    private (long Quando, IReadOnlyDictionary<int, Partite> Cosa)? partiteLette;

    public string Cartella { get; } = cartella;

    public Diretta Diretta { get; } = new(cartella);

    public static bool CiSta(string? cartella) =>
        !string.IsNullOrEmpty(cartella) && Directory.Exists(Path.Combine(cartella, "steamapps"));

    /// <summary>Le cartelle steamapps, anche sugli altri dischi.</summary>
    public IReadOnlyList<string> Librerie()
    {
        var trovate = new List<string> { Cartella };
        var elenco = Vdf.DaFile(Path.Combine(Cartella, "steamapps", "libraryfolders.vdf"))?["libraryfolders"];
        foreach (var voce in elenco?.Voci ?? [])
        {
            // Nelle versioni vecchie di Steam il percorso era direttamente il valore
            if (int.TryParse(voce.Nome, out _) && (voce.Valore ?? voce.Testo("path")) is { Length: > 0 } percorso)
            {
                trovate.Add(percorso);
            }
        }
        var confronto = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        return [.. trovate.Select(p => Path.Combine(Path.GetFullPath(p), "steamapps")).Distinct(confronto).Where(Directory.Exists)];
    }

    /// <summary>
    /// I giochi su questo PC. Se Steam è aperto conta quello che sta facendo adesso, altrimenti l'ultimo stato che ha lasciato sul disco. Racconta
    /// riceve il perché di quelli da aggiornare, e di quelli lasciati fuori.
    /// </summary>
    public IReadOnlyList<Installato> Installati(bool aperto = false, Action<string>? racconta = null)
    {
        var giochi = new List<Installato>();
        var visti = new Dictionary<int, string>();
        foreach (var file in Manifesti())
        {
            var campi = Vdf.DaFile(file)?["AppState"];
            var id = (int)(campi?.Numero("appid") ?? 0);
            if (campi is null || id <= 0 || NonGiochi.Contains(id))
            {
                continue;
            }
            // Lo stesso gioco in due librerie: Steam tiene la scheda della prima, qualunque cosa dica, e l'altra non la tocca più
            if (!visti.TryAdd(id, file))
            {
                racconta?.Invoke($"{id} {campi.Testo("name")}: {file} è una copia che Steam non guarda, conta {visti[id]}");
                continue;
            }
            if (LeggiManifesto(file, campi, id, aperto, racconta) is { } gioco)
            {
                giochi.Add(gioco);
            }
        }
        return giochi;
    }

    /// <summary>Cambia quando cambia qualcosa nei giochi installati. Costa poco, si può chiedere spesso.</summary>
    public string Impronta()
    {
        var somma = new HashCode();
        foreach (var file in Manifesti())
        {
            somma.Add(file);
            somma.Add(Ritocco(file));
        }
        return somma.ToHashCode().ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Chi sta usando Steam. Con Steam aperto si sa per certo, altrimenti è l'ultimo che è entrato.
    /// </summary>
    public Persona? Chi(uint adesso = 0)
    {
        var utenti = Vdf.DaFile(Path.Combine(Cartella, "config", "loginusers.vdf"))?["users"]?.Voci ?? [];
        Vdf? scelto = null;
        foreach (var utente in utenti)
        {
            if (adesso != 0 && NumeroDi(utente) == adesso)
            {
                scelto = utente;
                break;
            }
            if (scelto is null || utente.Testo("MostRecent") == "1" ||
                (scelto.Testo("MostRecent") != "1" && utente.Numero("Timestamp") > scelto.Numero("Timestamp")))
            {
                scelto = utente;
            }
        }
        if (scelto is null)
        {
            return adesso == 0 ? null : new Persona(adesso, "");
        }
        return new Persona(NumeroDi(scelto), scelto.Testo("PersonaName"));
    }

    public IReadOnlyDictionary<int, Partite> Partite(Persona? persona)
    {
        if (persona is null)
        {
            return new Dictionary<int, Partite>();
        }
        var file = LocalConfig(persona);
        var ritocco = Ritocco(file);
        if (partiteLette is { } gia && gia.Quando == ritocco)
        {
            return gia.Cosa;
        }
        var partite = new Dictionary<int, Partite>();
        var giochi = Vdf.DaFile(file)?.Scendi("UserLocalConfigStore", "Software", "Valve", "Steam", "apps");
        foreach (var gioco in giochi?.Voci ?? [])
        {
            if (int.TryParse(gioco.Nome, out var id) && gioco.Valore is null)
            {
                partite[id] = new Partite((int)gioco.Numero("Playtime"), (int)gioco.Numero("Playtime2wks"), gioco.Numero("LastPlayed"));
            }
        }
        if (partite.Count > 0)
        {
            partiteLette = (ritocco, partite);
        }
        return partite;
    }

    /// <summary>
    /// I giochi della libreria che si riconoscono dal disco: quelli a cui si è giocato, e quelli di cui Steam
    /// tiene già la copertina. Un elenco completo Steam lo dà solo con una chiave personale.
    /// </summary>
    public IReadOnlySet<int> InLibreria(Persona? persona)
    {
        var trovati = Partite(persona).Where(p => p.Value.Minuti > 0).Select(p => p.Key).ToHashSet();
        try
        {
            foreach (var voce in Directory.EnumerateFileSystemEntries(CartellaImmagini))
            {
                // Una cartella per gioco, o nelle versioni vecchie un file che comincia con il numero
                if (int.TryParse(Path.GetFileName(voce).Split('_')[0], out var id))
                {
                    trovati.Add(id);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        trovati.ExceptWith(NonGiochi);
        return trovati;
    }

    /// <summary>L'immagine di un gioco che c'è già sul disco: prima quella scelta dalla persona, poi quella di Steam.</summary>
    public string? Trova(Immagine quale, int id, Persona? persona, bool soloMia = false)
    {
        if (persona is not null)
        {
            var mie = Path.Combine(DiPersona(persona), "config", "grid");
            var nome = id + quale switch { Immagine.Copertina => "p", Immagine.Sfondo => "_hero", Immagine.Logo => "_logo", _ => "" };
            foreach (var tipo in (string[])[".png", ".jpg", ".jpeg", ".webp"])
            {
                if (File.Exists(Path.Combine(mie, nome + tipo)))
                {
                    return Path.Combine(mie, nome + tipo);
                }
            }
        }
        if (soloMia)
        {
            return null;
        }
        string[] nomi = quale switch
        {
            Immagine.Copertina => ["library_600x900.jpg", "library_capsule.jpg"],
            Immagine.Sfondo => ["library_hero.jpg"],
            Immagine.Logo => ["logo.png", "library_logo.png"],
            _ => ["library_header.jpg", "header.jpg"],
        };
        var sua = Path.Combine(CartellaImmagini, id.ToString(CultureInfo.InvariantCulture));
        try
        {
            if (Directory.Exists(sua))
            {
                var file = Directory.EnumerateFiles(sua, "*", SearchOption.AllDirectories).ToList();
                return nomi.Select(n => file.Find(f => Path.GetFileName(f).Equals(n, StringComparison.OrdinalIgnoreCase)))
                    .FirstOrDefault(f => f is not null);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        return nomi.Select(n => Path.Combine(CartellaImmagini, $"{id}_{n}")).FirstOrDefault(File.Exists);
    }

    /// <summary>Gli screenshot fatti con F12 stanno qui, in una cartella per gioco.</summary>
    public string Screenshot(Persona persona) => Path.Combine(DiPersona(persona), "760", "remote");

    /// <summary>La cartella scelta in Steam per tenerne anche una copia a piena qualità, se c'è.</summary>
    public string? CopiaScreenshot(Persona persona) =>
        Vdf.DaFile(LocalConfig(persona))?.Ovunque("InGameOverlayScreenshotSaveUncompressedPath")?.Valore is { Length: > 0 } dove ? dove : null;

    private string DiPersona(Persona persona) => Path.Combine(Cartella, "userdata", persona.Numero.ToString(CultureInfo.InvariantCulture));

    private string LocalConfig(Persona persona) => Path.Combine(DiPersona(persona), "config", "localconfig.vdf");

    private string CartellaImmagini => Path.Combine(Cartella, "appcache", "librarycache");

    private IEnumerable<string> Manifesti()
    {
        foreach (var libreria in Librerie())
        {
            string[] file;
            try
            {
                file = Directory.GetFiles(libreria, "appmanifest_*.acf");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue;
            }
            foreach (var f in file.Order(StringComparer.Ordinal))
            {
                yield return f;
            }
        }
    }

    private Installato? LeggiManifesto(string file, Vdf campi, int id, bool aperto, Action<string>? racconta)
    {
        var nome = campi.Testo("name");
        if (DiLinux().IsMatch(nome))
        {
            racconta?.Invoke($"{id} {nome}: serve solo a Linux");
            return null;
        }
        var scritta = campi.Numero("StateFlags");
        var adesso = aperto ? Diretta.Somma(id) : null;
        // Che stia scaricando, o che sia in coda, lo dice solo la diretta. Chi presta dei file e basta è segnato sul disco
        var somma = adesso is { } viva ? viva | (scritta & SharedOnly) : scritta & ~(UpdateRunning | UpdateQueued);
        var fissata = campi.Numero("ScheduledAutoUpdate") is > 0 and var sulDisco ? sulDisco : aperto ? Diretta.Quando(id) : 0;
        var stato = Stato(somma, fissata > 0 || (adesso & (UpdateQueued | UpdateRunning | UpdatePaused)) > 0 || CeUnAggiornamento(campi));
        var turno = stato is not (StatoGioco.DaAggiornare or StatoGioco.InCoda) ? Turno.Nessuno
            // Fatto partire a mano finisce in coda, anche se l'ora fissata resta scritta
            : (somma & UpdateQueued) != 0 ? Turno.InCoda
            : campi.Numero("AutoUpdateBehavior") == 1 ? Turno.AllAvvio
            : fissata > 0 ? Turno.Programmato
            : aperto ? Turno.Fuori
            : Turno.Nessuno;
        var quando = turno is Turno.Programmato ? fissata : 0;
        if (stato is not StatoGioco.Pronto || (scritta & (UpdateRequired | UpdatePaused | UpdateStarted)) != 0)
        {
            var come = stato switch
            {
                StatoGioco.Assente when (somma & SharedOnly) != 0 => "presta solo dei file a un altro gioco",
                StatoGioco.Assente => "disinstallato",
                StatoGioco.DaAggiornare => "da aggiornare",
                StatoGioco.InArrivo => "in download",
                StatoGioco.InPausa => "in pausa",
                StatoGioco.InCoda => "da finire di scaricare",
                _ => "ha il segno di un aggiornamento, ma niente da scaricare",
            };
            come += turno switch
            {
                Turno.InCoda => ", in coda",
                Turno.Programmato => string.Create(CultureInfo.InvariantCulture, $", programmato per {DateTimeOffset.FromUnixTimeSeconds(quando).LocalDateTime:yyyy-MM-dd HH:mm}"),
                Turno.AllAvvio => ", solo quando si avvia",
                Turno.Fuori => ", non programmato",
                _ => "",
            };
            racconta?.Invoke($"{id} {nome}: {come}, StateFlags {scritta}{(adesso is null ? "" : $" e adesso {adesso}")}, " +
                string.Join(", ", DellAggiornamento.Select(c => $"{c} {campi.Numero(c)}")));
        }
        if (stato is StatoGioco.Assente)
        {
            return null;
        }
        var tutti = campi.Numero("BytesToDownload");
        double? avanzamento = stato is StatoGioco.InPausa && tutti > 0 ? Math.Clamp((double)campi.Numero("BytesDownloaded") / tutti, 0, 1) : null;
        var dove = Path.Combine(Path.GetDirectoryName(file)!, "common", campi.Testo("installdir"));
        return new Installato(id, nome.Length > 0 ? nome : $"Gioco {id}", stato, turno, quando, avanzamento, tutti, campi.Numero("SizeOnDisk"), dove, campi.Numero("LastPlayed"));
    }

    /// <summary>
    /// StateFlags è una somma. Un gioco che presta soltanto dei file a un altro ha una scheda anche lui, ma per Steam non è installato: succede
    /// a FINAL FANTASY XIV quando c'è solo la prova gratuita. Un aggiornamento cominciato non vuol dire che stia scaricando, e i segni
    /// dell'aggiornamento da soli non bastano, perché possono restare accesi quando non c'è niente da scaricare.
    /// </summary>
    public static StatoGioco Stato(long somma, bool ceUnAggiornamento) => somma switch
    {
        _ when somma == 0 || (somma & (SharedOnly | Uninstalled)) != 0 => StatoGioco.Assente,
        // Quando si apre un gioco Steam ricontrolla i suoi file: gira un attimo anche se non c'è niente da aggiornare
        _ when (somma & UpdateRunning) != 0 && (somma & (UpdateRequired | UpdateStarted)) != 0 => StatoGioco.InArrivo,
        _ when (somma & FullyInstalled) == 0 => (somma & UpdatePaused) != 0 ? StatoGioco.InPausa : StatoGioco.InCoda,
        _ when !ceUnAggiornamento || (somma & (UpdateRequired | UpdatePaused | UpdateStarted)) == 0 => StatoGioco.Pronto,
        _ => (somma & UpdatePaused) != 0 ? StatoGioco.InPausa : StatoGioco.DaAggiornare,
    };

    /// <summary>Un aggiornamento che c'è davvero ha un'ora fissata, una versione da raggiungere o qualcosa ancora da scaricare.</summary>
    private static bool CeUnAggiornamento(Vdf campi) =>
        (campi.Numero("TargetBuildID") is not 0 and var nuova && nuova != campi.Numero("buildid")) ||
        campi.Numero("BytesToDownload") > campi.Numero("BytesDownloaded");

    // Gli strumenti con cui Steam fa girare i giochi su Linux. Su un disco in comune con Linux ci sono anche qui
    [GeneratedRegex(@"^(Proton (\d|Experimental|Hotfix|Next|BattlEye|EasyAntiCheat)|Steam Linux Runtime)")]
    private static partial Regex DiLinux();

    private static uint NumeroDi(Vdf utente) =>
        long.TryParse(utente.Nome, out var lungo) && lungo > ZeroDegliAccount ? (uint)(lungo - ZeroDegliAccount) : 0;

    private static long Ritocco(string file)
    {
        try
        {
            return File.GetLastWriteTimeUtc(file).Ticks;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
