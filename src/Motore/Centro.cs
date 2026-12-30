using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using static GamingCenter.Motore.Lingua;

namespace GamingCenter.Motore;

/// <summary>Cosa fa la finestra quando la si riduce o la si chiude.</summary>
public enum Sparendo
{
    /// <summary>Lo chiede ogni volta.</summary>
    Chiedi,

    /// <summary>Sparisce, e il programma resta attivo vicino all'orologio.</summary>
    Sfondo,

    /// <summary>Come le altre finestre: ridotta va nella barra, chiusa si spegne.</summary>
    Normale,
}

/// <summary>Le scelte della persona.</summary>
public sealed record Impostazioni
{
    /// <summary>it o en. Null finché la persona non sceglie: allora vale quella di Windows.</summary>
    public string? Lingua { get; init; }

    /// <summary>I trailer partono da soli, senza audio, dietro al gioco scelto.</summary>
    public bool Trailer { get; init; } = true;

    /// <summary>Quando parte un gioco la finestra si riduce a icona, e torna quando si chiude.</summary>
    public bool Riduci { get; init; } = true;

    public Sparendo Riducendo { get; init; }

    public Sparendo Chiudendo { get; init; }

    /// <summary>Quando è in background dice cos'è finito e cosa c'è di nuovo, con le notifiche di Windows.</summary>
    public bool Avvisi { get; init; } = true;

    /// <summary>Le altre cartelle in cui la persona tiene i suoi screenshot.</summary>
    public string[] Cartelle { get; init; } = [];

    public int Volume { get; init; } = 60;

    /// <summary>Ha già detto dov'è che va a nascondersi.</summary>
    public bool Presentato { get; init; }
}

/// <summary>
/// Tiene insieme i pezzi e parla con la finestra. La finestra chiede {"n":1,"c":"comando","d":{...}} e riceve
/// {"n":1,"ok":true,"d":...}; quando succede qualcosa le arriva {"ev":"nome","d":...}.
/// </summary>
public sealed class Centro : IDisposable
{
    public const string Versione = "1.0.5";

    private readonly string cartella;
    private readonly ISistema sistema;
    private readonly HttpClient rete;
    private readonly Dictionary<string, Func<JsonNode?, Task<object?>>> comandi;
    private volatile bool chiuso;

    public Centro(string cartella, ISistema sistema, IWinget winget, HttpClient? rete = null, string anthropic = Assistente.Anthropic)
    {
        (this.cartella, this.sistema) = (cartella, sistema);
        Diario = new Diario(Path.Combine(cartella, "diario.txt"));
        Scelte = Dati.Leggi<Impostazioni>(FileScelte) ?? new Impostazioni();
        Parla(Scelte.Lingua ?? DiWindows);
        this.rete = rete ?? CreaRete();
        Catalogo = Catalogo.Carica();
        Negozio = new Negozio(this.rete, Path.Combine(cartella, "negozio"));
        Giochi = new Giochi(sistema, Negozio, Diario);
        Programmi = new Programmi(Catalogo, winget, sistema, Diario);
        Catture = new Catture(Giochi, Negozio, sistema);
        Figure = new Figure(Giochi, Programmi, Catture, Catalogo, sistema, this.rete, cartella);
        Driver = new Driver(this.rete, sistema, Diario, cartella);
        Proprio = new Proprio(this.rete, Diario);
        Avvisi = new Avvisi(Programmi, Catalogo, Driver, Proprio, sistema) { Voluti = () => Scelte.Avvisi };
        Assistente = new Assistente(this.rete, sistema, Giochi, Programmi, Driver, Catalogo, Negozio, Diario, cartella, anthropic);
        Giochi.Cambiati += () => Avvisa("giochi");
        Giochi.Acceso += id => Avvisa("acceso", id);
        Programmi.Cambiati += () => Avvisa("programmi");
        Programmi.Avanza += lavoro => Avvisa("lavoro", lavoro);
        Driver.Cambiato += () => Avvisa("driver");
        Proprio.Cambiata += () => Avvisa("nuova", Proprio.Nuova);
        Assistente.Dice += cosa => Avvisa("ia", cosa);
        comandi = Comandi();
    }

    /// <summary>Un messaggio per la finestra, già in JSON. Può arrivare da qualunque thread.</summary>
    public event Action<string>? Manda;

    /// <summary>La pagina chiede qualcosa alla finestra: riduci, ingrandisci, chiudi, le risposte alla domanda che le due fanno, e pronta quando si può vedere.</summary>
    public event Action<string>? PerLaFinestra;

    public Catalogo Catalogo { get; }
    public Negozio Negozio { get; }
    public Giochi Giochi { get; }
    public Programmi Programmi { get; }
    public Driver Driver { get; }
    public Proprio Proprio { get; }
    public Catture Catture { get; }
    public Figure Figure { get; }
    public Avvisi Avvisi { get; }
    public Assistente Assistente { get; }
    public Diario Diario { get; }
    public Impostazioni Scelte { get; private set; }

    private string FileScelte => Path.Combine(cartella, "impostazioni.json");

    public static HttpClient CreaRete()
    {
        var rete = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            ConnectTimeout = TimeSpan.FromSeconds(8),
        })
        {
            Timeout = TimeSpan.FromSeconds(25),
            MaxResponseContentBufferSize = 32 * 1024 * 1024,
        };
        rete.DefaultRequestHeaders.UserAgent.ParseAdd($"Mozilla/5.0 (Windows NT 10.0; Win64; x64) GamingCenter/{Versione}");
        rete.DefaultRequestHeaders.AcceptLanguage.ParseAdd(InInglese ? "en-US,en;q=0.9" : "it-IT,it;q=0.9,en;q=0.5");
        return rete;
    }

    /// <summary>Si chiama quando la finestra è pronta a ricevere.</summary>
    public void Comincia()
    {
        Giochi.Sorveglia();
        Avvisi.Comincia();
        _ = Task.Run(() => Programmi.Controlla());
        _ = Task.Run(Driver.Comincia);
        _ = Task.Run(() => Proprio.Controlla());
    }

    /// <summary>La finestra è tornata davanti: si guarda cosa è cambiato intanto.</summary>
    public Task Riguarda() => Task.WhenAll(Driver.Riguarda(), Programmi.Riguarda(), Task.Run(() => Giochi.Riguarda()));

    /// <summary>Vero solo la prima volta: dopo, la persona sa dove ritrovarlo.</summary>
    public bool Presentati()
    {
        if (Scelte.Presentato)
        {
            return false;
        }
        Tieni(Scelte with { Presentato = true });
        return true;
    }

    public void Avvisa(string evento, object? dati = null) =>
        Manda?.Invoke(JsonSerializer.Serialize(new { ev = evento, d = dati }, Dati.Json));

    public async Task<string> Rispondi(string richiesta)
    {
        long numero = 0;
        var nome = "";
        try
        {
            var messaggio = JsonNode.Parse(richiesta);
            numero = (long?)messaggio?["n"] ?? 0;
            nome = (string?)messaggio?["c"] ?? "";
            if (!comandi.TryGetValue(nome, out var comando))
            {
                throw new Problema($"Non conosco il comando «{nome}».");
            }
            return JsonSerializer.Serialize(new { n = numero, ok = true, d = await comando(messaggio?["d"]) }, Dati.Json);
        }
        catch (Exception e)
        {
            // Quello che si interrompe perché ci si sta chiudendo non è un errore
            if (!chiuso)
            {
                Diario.Scrivi(nome.Length > 0 ? nome : "finestra", e);
            }
            var testo = e is Problema p ? p.Testo : Dico(Programmi.Storto);
            return JsonSerializer.Serialize(new { n = numero, ok = false, e = testo }, Dati.Json);
        }
    }

    public void Dispose()
    {
        chiuso = true;
        Avvisi.Dispose();
        Giochi.Dispose();
        Programmi.Dispose();
        rete.Dispose();
    }

    // --- Dentro ---

    private Dictionary<string, Func<JsonNode?, Task<object?>>> Comandi() => new()
    {
        // La pagina la chiede prima di tutto il resto: le frasi le ha scritte in italiano, e se serve si porta via il dizionario
        ["lingua"] = _ => Subito(new { codice = Codice, luogo = Modi.Name, parole = InInglese ? Parole : null }),
        ["avvio"] = _ => Subito(new
        {
            versione = Versione,
            sezioni = Sezioni(),
            giochi = Giochi.Elenco(),
            programmi = StatoProgrammi(),
            driver = Driver.Stato,
            nuova = Proprio.Nuova,
            scelte = Scelte,
            pc = sistema.Pc,
        }),
        ["giochi"] = _ => Subito(Giochi.Elenco()),
        ["programmi"] = _ => Subito(StatoProgrammi()),
        ["programmi.controlla"] = async _ =>
        {
            await Task.WhenAll(Programmi.Controlla(), Driver.Controlla(), Proprio.Controlla(), Task.Run(() => Giochi.Riguarda(tutto: true)));
            return StatoProgrammi();
        },

        ["driver"] = _ => Subito(Driver.Stato),
        ["driver.sito"] = _ => Fatto(() => sistema.Apri(Driver.Pagina)),
        ["driver.novita"] = _ => Fatto(() => sistema.Apri(Driver.Novita ?? Driver.Pagina)),

        ["gioco.scheda"] = async d => await Scheda(Numero(d)),
        ["gioco.novita"] = async d => await Negozio.Novita(Numero(d)),
        ["gioco.avvia"] = d => Fatto(() => Giochi.Avvia(Numero(d))),
        ["gioco.installa"] = d => Fatto(() => Giochi.Installa(Numero(d))),
        ["gioco.togli"] = d => Fatto(() => Giochi.Togli(Numero(d))),
        ["gioco.cartella"] = d => Fatto(() => Giochi.Cartella(Numero(d))),
        ["gioco.negozio"] = d => Fatto(() => Giochi.Negozio(Numero(d))),
        ["gioco.annuncio"] = d => Fatto(() => Annuncio(Parola(d, "indirizzo"))),
        ["steam.scaricamenti"] = _ => Fatto(Giochi.Scaricamenti),

        ["screenshot"] = async _ => await Screenshot(),
        ["screenshot.album"] = async d => await Album(Parola(d, "album")) is { } a ? new
        {
            a.Chiave,
            a.Gioco,
            a.Nome,
            a.Catture,
            Da = a.Catture.GroupBy(c => c.Da).Select(g => new { Chiave = g.Key, Nome = Catture.Posto(g.Key), Quanti = g.Count() }),
        } : null,
        ["screenshot.cartella"] = async d => MostraScreenshot((await Album(Parola(d, "album")))?.Catture.FirstOrDefault(c => c.Da == Parola(d, "da"))?.File),
        ["screenshot.mostra"] = d => Subito(MostraScreenshot(Catture.File(Parola(d, "chiave")))),
        ["screenshot.aggiungi"] = async _ => await Aggiungi() ? await Screenshot() : null,
        ["screenshot.togli"] = async d =>
        {
            Tieni(Scelte with { Cartelle = [.. Scelte.Cartelle.Where(c => c != Parola(d, "cartella"))] });
            return await Screenshot();
        },

        ["scopri"] = async _ => (await Negozio.Vetrine()).Select(v => new { Titolo = Dico(v.Titolo), Testo = Dico(v.Testo), Giochi = Riassunti(v.Giochi) }),
        ["scopri.cerca"] = async d => Riassunti(await Negozio.Cerca(Parola(d, "testo"))),

        ["programmi.cerca"] = d => Subito(Catalogo.Cerca(Parola(d, "testo")).Where(DaMostrare).Select(p => p.Id)),
        ["programma.installa"] = d => Fatto(() => Programmi.Metti(Parola(d, "id"), Cosa.Installa)),
        ["programma.aggiorna"] = d => Fatto(() => Programmi.Metti(Parola(d, "id"), Cosa.Aggiorna)),
        ["programma.togli"] = d => Fatto(() => Programmi.Metti(Parola(d, "id"), Cosa.Togli)),
        ["programma.daWindows"] = _ => Fatto(() => sistema.Apri("ms-settings:appsfeatures")),
        ["programma.annulla"] = d => Fatto(() => Programmi.Annulla(Parola(d, "id"))),
        ["programma.scorda"] = d => Fatto(() => Programmi.Scorda(Parola(d, "id"))),
        ["programma.apri"] = d => Fatto(() => Programmi.Apri(Parola(d, "id"))),
        ["programma.sito"] = d => Fatto(() => Sito(Parola(d, "id"))),
        ["programma.guida"] = d => Fatto(() => sistema.Apri(Catalogo.Trova(Parola(d, "id"))?.Guida ?? throw new Problema("Questo programma non ha una guida."))),
        ["programmi.aggiorna"] = _ => Subito(Programmi.AggiornaTutti()),

        ["ia"] = _ => Subito(new { chiave = Assistente.HaChiave }),
        ["ia.chiave"] = async d =>
        {
            await Assistente.Ricorda(Parola(d, "chiave"));
            return null;
        },
        ["ia.scorda"] = _ => Fatto(Assistente.Scorda),
        ["ia.chiedi"] = d =>
        {
            var testo = Parola(d, "testo").Trim();
            _ = testo.Length is > 0 and <= 4000 ? Task.Run(() => Assistente.Chiedi(testo)) : throw new Problema("La domanda è vuota, o troppo lunga.");
            return Subito(null);
        },
        ["ia.ferma"] = _ => Fatto(Assistente.Ferma),
        ["ia.ricomincia"] = _ => Fatto(Assistente.Ricomincia),
        ["ia.console"] = _ => Fatto(() => sistema.Apri("https://platform.claude.com/settings/keys")),

        ["scelte"] = d => Subito(Scegli(d)),
        ["progetto"] = _ => Fatto(() => sistema.Apri(Proprio.Pagina)),
        ["progetto.novita"] = _ => Fatto(() => sistema.Apri($"{Proprio.Pagina}/blob/main/{(InInglese ? "CHANGELOG.md" : "CHANGELOG.it.md")}")),
        ["progetto.scarica"] = _ => Fatto(() => sistema.Apri($"{Proprio.Pagina}/releases/latest")),
        ["diario"] = _ => Fatto(() => sistema.ApriCartella(cartella)),
        ["finestra"] = d => Fatto(() => PerLaFinestra?.Invoke(Parola(d, "cosa"))),
    };

    private object StatoProgrammi() => new
    {
        elenco = Programmi.Elenco().Select(ConLaVersione),
        controllato = Programmi.Controllato,
        guaio = Programmi.Guaio,
    };

    /// <summary>La NVIDIA App e AMD Software su winget non ci sono: le loro versioni le sa chi chiede dei driver.</summary>
    private StatoProgramma ConLaVersione(StatoProgramma s) => Catalogo.Trova(s.Id) is not { Winget: null, Scheda: { } marca } || Driver.Stato is not { App: { } ultima } driver || driver.Marca != marca
        ? s : s with { Ultima = ultima, Versione = marca == "amd" ? driver.Installato : sistema.Versione("NVIDIA app") };

    private IEnumerable<object> Sezioni() => Catalogo.Sezioni.Select(s => new
    {
        s.Id,
        Titolo = Dico(s.Titolo),
        Testo = Dico(s.Testo),
        Gruppi = s.Gruppi.Select(g => new
        {
            Titolo = Dico(g.Titolo),
            Testo = g.Testo is null ? null : Dico(g.Testo),
            g.Driver,
            Programmi = g.Programmi.Where(DaMostrare).Select(p => new
            {
                p.Id,
                p.Nome,
                Testo = Dico(p.Testo),
                Installabile = p.Winget is not null,
                p.DaSolo,
                Perdi = p.Perdi is null ? null : Dico(p.Perdi),
                Negozio = p.Negozio is not null,
                Pagina = p.Pagina is not null,
                Guida = p.Guida is not null,
            }),
        }),
    });

    /// <summary>A chi ha una NVIDIA i driver AMD non servono. Se la scheda non si riconosce si mostra tutto.</summary>
    private bool DaMostrare(Programma p) => p.Scheda is null || sistema.Pc.Marca.Length == 0 || p.Scheda == sistema.Pc.Marca;

    private async Task<object?> Scheda(int id)
    {
        var gioco = Giochi.Elenco().Giochi.FirstOrDefault(g => g.Id == id);
        Articolo? articolo = null;
        Detto? guaio = null;
        try
        {
            articolo = await Negozio.Articolo(id);
        }
        catch (Problema p) when (gioco is not null)
        {
            // Il gioco c'è: la scheda si apre lo stesso, solo più povera
            guaio = p.Testo;
        }
        if (gioco is null && articolo is null)
        {
            throw new Problema("Il negozio di Steam non mostra più questo gioco.");
        }
        return new { gioco, articolo, guaio, logo = gioco?.Logo ?? [Motore.Giochi.LogoDi(id)] };
    }

    private IEnumerable<object> Riassunti(IEnumerable<Articolo> articoli)
    {
        var miei = Giochi.Elenco().Giochi.ToDictionary(g => g.Id, g => g.Stato);
        return articoli.Select(a => new
        {
            a.Id,
            a.Nome,
            a.Descrizione,
            Manifesto = a.Manifesto ?? a.Testata,
            a.Sfondo,
            Assaggio = a.Trailer.FirstOrDefault()?.Assaggio,
            Trailer = a.Trailer.FirstOrDefault()?.Video,
            a.Prezzo,
            a.Gratis,
            a.Atteso,
            a.Uscita,
            Mio = miei.TryGetValue(a.Id, out var stato) ? stato : (StatoGioco?)null,
        });
    }

    private Impostazioni Scegli(JsonNode? nuove)
    {
        var scelte = Tieni(Scelte with
        {
            Lingua = Parola(nuove, "lingua") is Italiano or Inglese ? Parola(nuove, "lingua") : Scelte.Lingua,
            Trailer = (bool?)nuove?["trailer"] ?? Scelte.Trailer,
            Riduci = (bool?)nuove?["riduci"] ?? Scelte.Riduci,
            Riducendo = Enum.TryParse<Sparendo>(Parola(nuove, "riducendo"), true, out var riducendo) ? riducendo : Scelte.Riducendo,
            Chiudendo = Enum.TryParse<Sparendo>(Parola(nuove, "chiudendo"), true, out var chiudendo) ? chiudendo : Scelte.Chiudendo,
            Avvisi = (bool?)nuove?["avvisi"] ?? Scelte.Avvisi,
            Volume = Math.Clamp((int?)nuove?["volume"] ?? Scelte.Volume, 0, 100),
        });
        if ((scelte.Lingua ?? DiWindows) != Codice)
        {
            // La pagina si ricarica da sé, e la conversazione con Claude con lei: ricomincia in quella nuova
            Parla(scelte.Lingua!);
            Assistente.Ricomincia();
            Giochi.Traduci();
        }
        return scelte;
    }

    private Impostazioni Tieni(Impostazioni nuove)
    {
        Scelte = nuove;
        Dati.Scrivi(FileScelte, nuove);
        return nuove;
    }

    // --- Gli screenshot ---

    private async Task<object> Screenshot() => new
    {
        Album = (await Catture.Leggi(Scelte.Cartelle)).Select(a => new { a.Chiave, a.Gioco, a.Nome, Quanti = a.Catture.Count, a.Catture[0].Quando, Ultimi = a.Catture.Take(3).Select(c => c.Chiave) }),
        Scelte.Cartelle,
    };

    private async Task<Album?> Album(string chiave) => (await Catture.Leggi(Scelte.Cartelle)).FirstOrDefault(a => a.Chiave == chiave);

    private object? MostraScreenshot(string? file)
    {
        if (file is null || !File.Exists(file))
        {
            throw new Problema("Questo screenshot non c'è più.");
        }
        sistema.Mostra(file);
        return null;
    }

    private async Task<bool> Aggiungi()
    {
        if (await Task.Run(() => sistema.ScegliCartella(Dico("Dove tieni gli screenshot?"))) is not { } cartella)
        {
            return false;
        }
        Tieni(Scelte with { Cartelle = [.. Scelte.Cartelle.Append(cartella).Distinct(StringComparer.OrdinalIgnoreCase)] });
        return true;
    }

    private void Sito(string id)
    {
        var programma = Catalogo.Trova(id) ?? throw new Problema("Questo programma non è nel catalogo.");
        sistema.Apri(programma.Negozio is null ? Dico(programma.Sito) : $"ms-windows-store://pdp/?ProductId={programma.Negozio}");
    }

    /// <summary>Dalla finestra arrivano solo indirizzi di Steam: gli altri non si aprono.</summary>
    private void Annuncio(string indirizzo)
    {
        if (!Uri.TryCreate(indirizzo, UriKind.Absolute, out var dove) || dove is not { Scheme: "https", Host: "store.steampowered.com" })
        {
            throw new Problema("Questo indirizzo non è di Steam.");
        }
        sistema.Apri(dove.AbsoluteUri);
    }

    private static int Numero(JsonNode? d) => (int?)d?["id"] is > 0 and var id ? id : throw new Problema("Manca il numero del gioco.");

    private static string Parola(JsonNode? d, string nome) => (string?)d?[nome] ?? "";

    private static Task<object?> Subito(object? cosa) => Task.FromResult(cosa);

    private static Task<object?> Fatto(Action cosa)
    {
        cosa();
        return Task.FromResult<object?>(null);
    }
}
