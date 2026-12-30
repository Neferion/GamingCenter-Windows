namespace GamingCenter.Motore;

/// <summary>Un gioco come lo mostra la finestra: quello che sa il disco più quello che sa il negozio.</summary>
public sealed record Gioco(int Id, string Nome, StatoGioco Stato)
{
    /// <summary>Se aspetta, in che sezione della pagina Download di Steam si trova.</summary>
    public Turno Turno { get; init; }

    /// <summary>L'ora fissata da Steam, se è programmato.</summary>
    public long Quando { get; init; }
    public double? Avanzamento { get; init; }

    /// <summary>Quanto c'è da scaricare in tutto, se è in download.</summary>
    public long Peso { get; init; }
    public bool Acceso { get; init; }
    public long Spazio { get; init; }
    public int Minuti { get; init; }
    public int Recenti { get; init; }
    public long Ultima { get; init; }

    /// <summary>Le immagini, dalla preferita alla riserva.</summary>
    public string[] Copertina { get; init; } = [];
    public string[] Sfondo { get; init; } = [];
    public string[] Logo { get; init; } = [];
    public string? Trailer { get; init; }
    public string? Assaggio { get; init; }
}

/// <summary>
/// Falso in Completa vuol dire che stanno ancora arrivando nomi e copertine dal negozio. Con Steam chiuso, quello che c'è da aggiornare è
/// l'ultimo che Steam ha scritto, e può essere cambiato.
/// </summary>
public sealed record Raccolta(bool CeSteam, bool SteamAperto, string? Persona, bool Completa, IReadOnlyList<Gioco> Giochi);

/// <summary>I giochi di Steam di questo PC, sempre aggiornati.</summary>
public sealed class Giochi : IDisposable
{
    private readonly ISistema sistema;
    private readonly Negozio negozio;
    private readonly Diario diario;
    private readonly CancellationTokenSource chiusura = new();
    private readonly Lock chiave = new();
    private readonly HashSet<string> raccontati = [];
    private Steam? steam;
    private string impronta = "";
    private bool completa;
    private bool interrotta;
    private long riprovaAlle;
    private int acceso;
    private bool aperto;
    private string guaio = "";
    private IReadOnlyList<Gioco> ultimi = [];

    public Giochi(ISistema sistema, Negozio negozio, Diario diario)
    {
        (this.sistema, this.negozio, this.diario) = (sistema, negozio, diario);
        Guarda();
    }

    public event Action? Cambiati;

    /// <summary>È partito un gioco, o si è chiuso: allora il numero è 0.</summary>
    public event Action<int>? Acceso;

    /// <summary>Quanto si aspetta prima di richiedere nomi e copertine, se la rete non c'era.</summary>
    public TimeSpan Attesa { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Con la finestra nascosta si guarda il disco più di rado.</summary>
    public bool Riposo { get; set; }

    /// <summary>Dove Steam tiene le sue cose, se c'è.</summary>
    public Steam? Steam
    {
        get { lock (chiave) { return steam; } }
    }

    /// <summary>È cambiata la lingua: nomi, descrizioni e generi si richiedono a Steam in quella nuova.</summary>
    public void Traduci() => _ = Completa(chiusura.Token);

    /// <summary>I giochi installati a cui si è giocato per ultimi, com'erano l'ultima volta che li si è letti: qui il disco non si tocca.</summary>
    public IEnumerable<Gioco> Recenti => ultimi.Where(g => g is { Ultima: > 0, Stato: StatoGioco.Pronto or StatoGioco.DaAggiornare });

    /// <summary>Guarda subito, senza aspettare il prossimo giro. Se lo chiede la persona si rilegge tutto, anche se non sembra cambiato niente.</summary>
    public void Riguarda(bool tutto = false)
    {
        Guarda();
        if (tutto)
        {
            Cambiati?.Invoke();
        }
    }

    public void Sorveglia() => _ = Task.Run(async () =>
    {
        try
        {
            await Completa(chiusura.Token);
            for (var giro = 1; ; giro++)
            {
                await Task.Delay(2500, chiusura.Token);
                // Sapere se un gioco si è chiuso non costa niente, e la finestra deve tornare subito
                if (!Riposo || giro % 5 == 0 || sistema.GiocoAcceso != acceso)
                {
                    Guarda();
                }
                if (interrotta && Environment.TickCount64 >= riprovaAlle)
                {
                    await Completa(chiusura.Token);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    });

    /// <summary>Quello che si sa adesso, senza aspettare la rete.</summary>
    public Raccolta Elenco()
    {
        var qui = Steam;
        if (qui is null)
        {
            return new Raccolta(false, false, null, true, []);
        }
        var chi = qui.Chi(sistema.AccountSteam);
        var partite = qui.Partite(chi);
        var installati = qui.Installati(aperto, Racconta).ToDictionary(g => g.Id);
        var schede = negozio.Pronti(installati.Keys.Union(qui.InLibreria(chi)));
        var giochi = new List<Gioco>();
        foreach (var gioco in installati.Values)
        {
            var scheda = schede.GetValueOrDefault(gioco.Id);
            if (scheda is null or { EUnGioco: true })
            {
                giochi.Add(Unisci(gioco.Id, scheda, gioco, partite.GetValueOrDefault(gioco.Id), qui, chi));
            }
        }
        foreach (var scheda in schede.Values)
        {
            if (scheda.Tipo == 0 && !installati.ContainsKey(scheda.Id))
            {
                giochi.Add(Unisci(scheda.Id, scheda, null, partite.GetValueOrDefault(scheda.Id), qui, chi));
            }
        }
        ultimi = [.. giochi.OrderByDescending(g => g.Ultima).ThenBy(g => g.Nome, StringComparer.CurrentCultureIgnoreCase)];
        return new Raccolta(true, aperto, chi?.Nome, completa, ultimi);
    }

    public void Avvia(int id) => sistema.Apri($"steam://rungameid/{id}");

    public void Installa(int id) => sistema.Apri($"steam://install/{id}");

    public void Togli(int id) => sistema.Apri($"steam://uninstall/{id}");

    /// <summary>La pagina del negozio, dentro Steam se c'è.</summary>
    public void Negozio(int id) => sistema.Apri(Steam is null ? $"https://store.steampowered.com/app/{id}" : $"steam://store/{id}");

    /// <summary>Gli aggiornamenti li fa Steam: qui si apre la sua pagina dei download.</summary>
    public void Scaricamenti() => sistema.Apri("steam://open/downloads");

    public void Cartella(int id)
    {
        if (Steam?.Installati().FirstOrDefault(g => g.Id == id) is not { } gioco || !Directory.Exists(gioco.Cartella))
        {
            throw new Problema("Non trovo la cartella di questo gioco.");
        }
        sistema.ApriCartella(gioco.Cartella);
    }

    public void Dispose() => chiusura.Cancel();

    // --- Dentro ---

    private Gioco Unisci(int id, Articolo? scheda, Installato? qui, Partite? partite, Steam steam, Persona? chi)
    {
        string[] Figure(Immagine quale, params string?[] dalNegozio)
        {
            var nome = quale.ToString().ToLowerInvariant();
            var mia = steam.Trova(quale, id, chi, soloMia: true) is not null;
            var sua = mia || steam.Trova(quale, id, chi) is not null;
            // Quella che si è scelta in Steam vince. Poi il negozio, che le ha più nitide, e il disco quando manca la rete
            return [.. (mia ? new[] { $"/steam/{id}/{nome}" } : []), .. dalNegozio.OfType<string>(), .. (sua && !mia ? new[] { $"/steam/{id}/{nome}" } : [])];
        }
        var logo = Figure(Immagine.Logo);
        return new Gioco(id, qui?.Nome is { } nome && scheda is null ? nome : scheda?.Nome ?? qui!.Nome, qui?.Stato ?? StatoGioco.Assente)
        {
            Turno = qui?.Turno ?? Turno.Nessuno,
            Quando = qui?.Quando ?? 0,
            Avanzamento = qui?.Avanzamento,
            Peso = qui is { Stato: StatoGioco.InArrivo } ? qui.Peso : 0,
            Acceso = acceso == id,
            Spazio = qui?.Spazio ?? 0,
            Minuti = partite?.Minuti ?? 0,
            Recenti = partite?.Recenti ?? 0,
            Ultima = Math.Max(partite?.Ultima ?? 0, qui?.Ultima ?? 0),
            Copertina = Figure(Immagine.Copertina, scheda?.Copertina),
            Sfondo = Figure(Immagine.Sfondo, scheda?.Sfondo),
            // Il logo il negozio non lo elenca: questo indirizzo vale per quasi tutti, e se manca c'è il nome scritto
            Logo = logo.Length > 0 ? logo : [LogoDi(id)],
            Trailer = scheda?.Trailer.FirstOrDefault()?.Video,
            Assaggio = scheda?.Trailer.FirstOrDefault()?.Assaggio,
        };
    }

    /// <summary>Se un aggiornamento sembra inventato, nel diario c'è quello che ha scritto Steam. Ogni cosa si dice una volta sola.</summary>
    private void Racconta(string cosa)
    {
        bool nuova;
        lock (chiave)
        {
            nuova = raccontati.Add(cosa);
        }
        if (nuova)
        {
            diario.Scrivi("steam", cosa);
        }
    }

    public static string LogoDi(int id) => $"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{id}/logo.png";

    private void Guarda()
    {
        try
        {
            var dove = sistema.CartellaSteam;
            var adesso = Motore.Steam.CiSta(dove) ? Steam is { } gia && gia.Cartella == dove ? gia : new Steam(dove!) : null;
            var gioco = sistema.GiocoAcceso;
            var va = adesso is not null && sistema.SteamAperto;
            if (va)
            {
                adesso!.Diretta.Leggi();
            }
            var nuova = adesso is null ? "" : $"{adesso.Cartella} {adesso.Impronta()} {va} {adesso.Diretta.Passi} {sistema.AccountSteam} {gioco}";
            bool cambiato, partito;
            lock (chiave)
            {
                (cambiato, partito) = (nuova != impronta, gioco != acceso);
                (steam, impronta, acceso, aperto) = (adesso, nuova, gioco, va);
            }
            if (partito)
            {
                Acceso?.Invoke(gioco);
            }
            if (cambiato)
            {
                Cambiati?.Invoke();
                if (completa)
                {
                    _ = Completa(chiusura.Token);
                }
            }
        }
        catch (Exception e)
        {
            // Qualunque cosa succeda si riprova al prossimo giro: se ci si fermasse qui, i giochi resterebbero com'erano
            if (guaio != e.Message)
            {
                guaio = e.Message;
                diario.Scrivi("steam", e);
            }
        }
    }

    /// <summary>Chiede al negozio nomi e immagini che ancora mancano. A gruppi, così la libreria si riempie mentre arrivano.</summary>
    private async Task Completa(CancellationToken stop)
    {
        try
        {
            if (Steam is { } qui)
            {
                var chi = qui.Chi(sistema.AccountSteam);
                var partite = qui.Partite(chi);
                var installati = qui.Installati().Select(g => g.Id).ToHashSet();
                var numeri = installati.Union(qui.InLibreria(chi))
                    .OrderByDescending(installati.Contains).ThenByDescending(n => partite.GetValueOrDefault(n)?.Ultima ?? 0).ToList();
                foreach (var gruppo in numeri.Chunk(100))
                {
                    if (await negozio.Rinfresca(gruppo, stop))
                    {
                        Cambiati?.Invoke();
                    }
                }
            }
            interrotta = false;
        }
        catch (Problema p)
        {
            if (!interrotta)
            {
                diario.Scrivi("negozio", p);
            }
            (interrotta, riprovaAlle) = (true, Environment.TickCount64 + (long)Attesa.TotalMilliseconds);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            diario.Scrivi("negozio", e);
        }
        if (!completa)
        {
            completa = true;
            Cambiati?.Invoke();
        }
    }
}
