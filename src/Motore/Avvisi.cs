using static GamingCenter.Motore.Lingua;

namespace GamingCenter.Motore;

/// <summary>Una notizia per chi non sta guardando la finestra. Pagina è quella che si apre cliccandoci sopra.</summary>
public sealed record Avviso(string Titolo, string Testo, string Pagina);

/// <summary>
/// Quando la finestra è nascosta tiene d'occhio i programmi: dice com'è andata un'installazione, e ogni tanto chiede a winget, a chi fa
/// la scheda video e a GitHub se è uscito qualcosa di nuovo. Mai mentre si gioca.
/// </summary>
public sealed class Avvisi : IDisposable
{
    private const string Aggiornamenti = "aggiornamenti";

    private readonly Programmi programmi;
    private readonly Driver driver;
    private readonly Proprio proprio;
    private readonly ISistema sistema;
    private readonly Catalogo catalogo;
    private readonly CancellationTokenSource chiusura = new();
    private readonly Lock chiave = new();
    private readonly List<Lavoro> conclusi = [];
    private readonly HashSet<string> detti = [];
    private bool nascosta;

    public Avvisi(Programmi programmi, Catalogo catalogo, Driver driver, Proprio proprio, ISistema sistema)
    {
        (this.programmi, this.catalogo, this.driver, this.proprio, this.sistema) = (programmi, catalogo, driver, proprio, sistema);
        programmi.Avanza += Concluso;
    }

    /// <summary>Una cosa da aggiornare: il segno che la distingue, come si chiama in un elenco, e cosa si dice quando è l'unica.</summary>
    private sealed record Vecchio(string Segno, Detto Nome, Detto Titolo, Detto Testo, bool Programma = false);

    /// <summary>C'è qualcosa da dire. Arriva solo con la finestra nascosta.</summary>
    public event Action<Avviso>? Arriva;

    /// <summary>Ogni quanto si richiede a winget, e ogni quanto si guarda se è ora.</summary>
    public TimeSpan Ogni { get; init; } = TimeSpan.FromHours(6);
    public TimeSpan Passo { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>La persona li vuole, gli avvisi?</summary>
    public required Func<bool> Voluti { get; init; }

    /// <summary>Quello che si vede nella finestra non serve dirlo.</summary>
    public bool Nascosta
    {
        get { lock (chiave) { return nascosta; } }
        set
        {
            lock (chiave)
            {
                nascosta = value;
                if (value)
                {
                    // Gli aggiornamenti che c'erano già li ha visti prima di andarsene
                    detti.UnionWith(Vecchi().Select(v => v.Segno));
                }
            }
        }
    }

    public void Comincia() => _ = Task.Run(async () =>
    {
        try
        {
            while (true)
            {
                await Task.Delay(Passo, chiusura.Token);
                if (Nascosta && Voluti() && programmi.DallUltimoControllo >= Ogni && sistema.GiocoAcceso == 0 && !programmi.Lavori().Any(l => l.InCorso))
                {
                    await Task.WhenAll(programmi.Controlla(chiusura.Token), driver.Controlla(chiusura.Token), proprio.Controlla(chiusura.Token));
                    Nuovi();
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    });

    public void Dispose()
    {
        programmi.Avanza -= Concluso;
        chiusura.Cancel();
    }

    /// <summary>Un lavoro è finito. Se in fila ce ne sono altri si aspetta: dieci aggiornamenti sono un avviso, non dieci.</summary>
    private void Concluso(Lavoro lavoro)
    {
        if (lavoro.InCorso)
        {
            return;
        }
        List<Lavoro> insieme;
        lock (chiave)
        {
            if (lavoro.Fase != Fase.Annullato)
            {
                conclusi.Add(lavoro);
            }
            if (programmi.Lavori().Any(l => l.InCorso) || conclusi.Count == 0)
            {
                return;
            }
            insieme = [.. conclusi];
            conclusi.Clear();
        }
        Di(Racconta(insieme, id => catalogo.Sezioni.First(s => s.Gruppi.Any(g => g.Programmi.Any(p => p.Id == id))).Id));
    }

    private void Nuovi()
    {
        List<Vecchio> nuovi;
        lock (chiave)
        {
            nuovi = [.. Vecchi().Where(v => !detti.Contains(v.Segno))];
            detti.UnionWith(nuovi.Select(v => v.Segno));
        }
        if (nuovi is [var uno])
        {
            Di(new Avviso(uno.Titolo, uno.Testo, Aggiornamenti));
        }
        else if (nuovi.Count > 0)
        {
            Di(new Avviso(nuovi.All(n => n.Programma) ? Dico($"{nuovi.Count} programmi hanno una versione nuova") : Dico("C'è qualcosa da aggiornare"),
                Elenca([.. nuovi.Select(n => n.Nome)]) + Detto.Nome("."), Aggiornamenti));
        }
    }

    private void Di(Avviso avviso)
    {
        if (Nascosta && Voluti())
        {
            Arriva?.Invoke(avviso);
        }
    }

    private IEnumerable<Vecchio> Vecchi()
    {
        foreach (var s in programmi.Elenco().Where(s => s.Presenza == Presenza.DaAggiornare))
        {
            var nome = catalogo.Trova(s.Id)!.Nome;
            yield return new($"{s.Id} {s.Ultima}", Detto.Nome(nome), Dico($"C'è una versione nuova di {nome}"), Dico("Si aggiorna da qui con un clic."), Programma: true);
        }
        if (driver.Stato is { Vecchio: true } stato)
        {
            yield return new($"driver {stato.Ultimo}", Dico("il driver della scheda video"), Dico($"È uscito il driver {stato.Ultimo}"), Dico($"La tua {stato.Scheda} ha ancora il {stato.Installato}."));
        }
        if (proprio.Nuova is { } nuova)
        {
            yield return new($"gaming center {nuova}", Dico("il Gaming Center"), Dico($"È uscito il Gaming Center {nuova}"), Dico("Si scarica dalla pagina degli aggiornamenti."));
        }
    }

    public static Avviso Racconta(IReadOnlyList<Lavoro> lavori, Func<string, string> sezione)
    {
        if (lavori is [var uno])
        {
            var titolo = uno switch
            {
                { Fase: Fase.Fallito, Cosa: Cosa.Installa } => Dico($"{uno.Nome} non si è installato"),
                { Fase: Fase.Fallito, Cosa: Cosa.Aggiorna } => Dico($"{uno.Nome} non si è aggiornato"),
                { Fase: Fase.Fallito } => Dico($"{uno.Nome} non si è disinstallato"),
                { InSospeso: true, Cosa: not Cosa.Aggiorna } => Dico($"{uno.Nome} aspetta una tua risposta"),
                { Cosa: Cosa.Installa } => Dico($"{uno.Nome} è installato"),
                { Cosa: Cosa.Aggiorna } => Dico($"{uno.Nome} è aggiornato"),
                _ => Dico($"{uno.Nome} è stato disinstallato"),
            };
            return new Avviso(titolo, uno.Messaggio ?? uno.Cosa switch
            {
                Cosa.Installa => Dico("È pronto da aprire."),
                Cosa.Aggiorna => Dico("È all'ultima versione."),
                _ => Dico("Su questo PC non c'è più."),
            }, sezione(uno.Id));
        }
        var bene = lavori.Where(l => l.Fase == Fase.Finito).Select(l => Detto.Nome(l.Nome)).ToList();
        var male = lavori.Where(l => l.Fase == Fase.Fallito).Select(l => Detto.Nome(l.Nome)).ToList();
        return new Avviso(
            male.Count == 0 ? Dico($"Ho finito: {bene.Count} programmi a posto") : bene.Count == 0 ? Dico($"Qualcosa è andato storto con {male.Count} programmi") : Dico("Ho finito, ma non tutto è andato bene"),
            string.Join(" ", new[] { bene.Count > 0 ? Dico($"A posto: {Elenca(bene)}.") : null, male.Count > 0 ? Dico($"Da riprovare: {Elenca(male)}.") : null }.OfType<Detto>()),
            Aggiornamenti);
    }

    private static Detto Elenca(IReadOnlyList<Detto> nomi) => nomi switch
    {
        [var solo] => solo,
        { Count: > 5 } => Dico($"{InFila(nomi.Take(4))} e altri {nomi.Count - 4}"),
        _ => Dico($"{InFila(nomi.SkipLast(1))} e {nomi[^1]}"),
    };

    private static Detto InFila(IEnumerable<Detto> nomi) => nomi.Aggregate((prima, poi) => prima + Detto.Nome(", ") + poi);
}
