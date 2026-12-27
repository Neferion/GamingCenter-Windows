namespace GamingCenter.Motore;

/// <summary>Una notizia per chi non sta guardando la finestra. Pagina è quella che si apre cliccandoci sopra.</summary>
public sealed record Avviso(string Titolo, string Testo, string Pagina);

/// <summary>
/// Quando la finestra è nascosta tiene d'occhio i programmi: dice com'è andata un'installazione, e ogni tanto chiede a winget, e a chi fa
/// la scheda video, se è uscito qualcosa di nuovo. Mai mentre si gioca.
/// </summary>
public sealed class Avvisi : IDisposable
{
    private const string Aggiornamenti = "aggiornamenti";
    private const string SuoDriver = "il driver della scheda video";

    private readonly Programmi programmi;
    private readonly Driver driver;
    private readonly ISistema sistema;
    private readonly Catalogo catalogo;
    private readonly CancellationTokenSource chiusura = new();
    private readonly Lock chiave = new();
    private readonly List<Lavoro> conclusi = [];
    private readonly HashSet<string> detti = [];
    private bool nascosta;

    public Avvisi(Programmi programmi, Catalogo catalogo, Driver driver, ISistema sistema)
    {
        (this.programmi, this.catalogo, this.driver, this.sistema) = (programmi, catalogo, driver, sistema);
        programmi.Avanza += Concluso;
    }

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
                    await Task.WhenAll(programmi.Controlla(chiusura.Token), driver.Controlla(chiusura.Token));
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
        List<string> nuovi;
        bool ancheIlDriver;
        lock (chiave)
        {
            var vecchi = Vecchi().Where(v => !detti.Contains(v.Segno)).ToList();
            detti.UnionWith(vecchi.Select(v => v.Segno));
            nuovi = [.. vecchi.Select(v => v.Nome)];
            ancheIlDriver = vecchi.Any(v => v.Nome == SuoDriver);
        }
        if (nuovi is [SuoDriver] && driver.Stato is { } stato)
        {
            Di(new Avviso($"È uscito il driver {stato.Ultimo}", $"Per la tua {stato.Scheda} hai ancora il {stato.Installato}.", Aggiornamenti));
        }
        else if (nuovi.Count > 0)
        {
            Di(new Avviso(nuovi.Count == 1 ? $"C'è una versione nuova di {nuovi[0]}" : ancheIlDriver ? "C'è qualcosa da aggiornare" : $"{nuovi.Count} programmi hanno una versione nuova",
                nuovi.Count == 1 ? "Si aggiorna da qui con un clic." : $"{Elenca(nuovi)}.", Aggiornamenti));
        }
    }

    private void Di(Avviso avviso)
    {
        if (Nascosta && Voluti())
        {
            Arriva?.Invoke(avviso);
        }
    }

    private IEnumerable<(string Segno, string Nome)> Vecchi()
    {
        foreach (var s in programmi.Elenco().Where(s => s.Presenza == Presenza.DaAggiornare))
        {
            yield return ($"{s.Id} {s.Ultima}", catalogo.Trova(s.Id)!.Nome);
        }
        if (driver.Stato is { Vecchio: true } stato)
        {
            yield return ($"driver {stato.Ultimo}", SuoDriver);
        }
    }

    public static Avviso Racconta(IReadOnlyList<Lavoro> lavori, Func<string, string> sezione)
    {
        if (lavori is [var uno])
        {
            var (bene_, male_, pronto) = uno.Cosa switch
            {
                Cosa.Installa => ("è installato", "non si è installato", "È pronto da aprire."),
                Cosa.Aggiorna => ("è aggiornato", "non si è aggiornato", "È all'ultima versione."),
                _ => ("non c'è più", "non si è disinstallato", "È stato disinstallato."),
            };
            var esito = uno.Fase == Fase.Fallito ? male_ : uno is { InSospeso: true, Cosa: not Cosa.Aggiorna } ? "aspetta una tua risposta" : bene_;
            return new Avviso($"{uno.Nome} {esito}", uno.Messaggio ?? pronto, sezione(uno.Id));
        }
        var bene = lavori.Where(l => l.Fase == Fase.Finito).Select(l => l.Nome).ToList();
        var male = lavori.Where(l => l.Fase == Fase.Fallito).Select(l => l.Nome).ToList();
        return new Avviso(
            male.Count == 0 ? $"Ho finito: {bene.Count} programmi a posto" : bene.Count == 0 ? $"Non è andata bene con {male.Count} programmi" : "Ho finito, ma non tutto è andato bene",
            string.Join(" ", new[] { bene.Count > 0 ? $"A posto: {Elenca(bene)}." : null, male.Count > 0 ? $"Da riprovare: {Elenca(male)}." : null }.OfType<string>()),
            Aggiornamenti);
    }

    private static string Elenca(IReadOnlyList<string> nomi) => nomi switch
    {
        [var solo] => solo,
        { Count: > 5 } => $"{string.Join(", ", nomi.Take(4))} e altri {nomi.Count - 4}",
        _ => $"{string.Join(", ", nomi.SkipLast(1))} e {nomi[^1]}",
    };
}
