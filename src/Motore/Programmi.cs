using System.Diagnostics;
using System.Threading.Channels;
using static GamingCenter.Motore.Lingua;

namespace GamingCenter.Motore;

public enum Cosa
{
    Installa,
    Aggiorna,
    Togli,
}

public enum Presenza
{
    /// <summary>Non è installato.</summary>
    Assente,
    Presente,
    DaAggiornare,

    /// <summary>Un servizio che si apre nel browser.</summary>
    Pagina,
}

/// <summary>Un'installazione, un aggiornamento o una rimozione, dall'attesa alla fine.</summary>
public sealed record Lavoro(string Id, string Nome, Cosa Cosa, Fase Fase)
{
    public long Fatti { get; init; }
    public long Tutti { get; init; }

    /// <summary>Quello che gli serve per funzionare, come .NET, mentre si installa prima di lui.</summary>
    public string? Prima { get; init; }

    /// <summary>Cosa è andato storto, o cosa resta da fare.</summary>
    public Detto? Messaggio { get; init; }

    /// <summary>Winget ha finito, ma il programma di installazione sta ancora lavorando per conto suo.</summary>
    public bool InSospeso { get; init; }

    public bool InCorso => Fase is not (Fase.Finito or Fase.Fallito or Fase.Annullato);
}

public sealed record StatoProgramma(string Id, Presenza Presenza, bool SiApre)
{
    /// <summary>Winget lo conosce, quindi sa anche disinstallarlo.</summary>
    public bool SiToglie { get; init; }

    public string? Versione { get; init; }
    public string? Ultima { get; init; }
    public Lavoro? Lavoro { get; init; }
}

/// <summary>
/// I programmi del catalogo su questo PC: quali ci sono, quali sono da aggiornare, e la fila dei lavori.
/// I lavori si fanno uno alla volta, come vuole il programma di installazione di Windows.
/// </summary>
public sealed class Programmi : IDisposable
{
    /// <summary>Quando non si sa dire di meglio.</summary>
    public const string Storto = "Qualcosa è andato storto. I dettagli sono nel diario: lo apri dalle Impostazioni.";

    private readonly Catalogo catalogo;
    private readonly IWinget winget;
    private readonly ISistema sistema;
    private readonly Diario diario;
    private readonly Lock chiave = new();
    private readonly SemaphoreSlim unoAllaVolta = new(1, 1);
    private readonly Dictionary<string, Lavoro> lavori = [];
    private readonly Dictionary<string, CancellationTokenSource> freni = [];
    private readonly Channel<string> fila = Channel.CreateUnbounded<string>();
    private readonly CancellationTokenSource chiusura = new();
    private readonly Dictionary<string, Pacchetto> pacchetti = [];
    private IReadOnlyList<VoceMenu> menu = [];
    private IReadOnlyList<string> tracce = [];
    private long ultimoControllo = Environment.TickCount64;
    private Detto? guaio;
    private bool controllato;

    public Programmi(Catalogo catalogo, IWinget winget, ISistema sistema, Diario diario)
    {
        (this.catalogo, this.winget, this.sistema, this.diario) = (catalogo, winget, sistema, diario);
        _ = Task.Run(Lavora);
    }

    /// <summary>Quanto si tiene ferma la fila per un programma di installazione che finisce per conto suo.</summary>
    public TimeSpan Pazienza { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>È cambiato l'elenco: va riletto.</summary>
    public event Action? Cambiati;

    /// <summary>Un lavoro è andato avanti.</summary>
    public event Action<Lavoro>? Avanza;

    /// <summary>Perché winget non risponde, o null se va tutto bene.</summary>
    public Detto? Guaio
    {
        get { lock (chiave) { return guaio; } }
    }

    /// <summary>Falso finché winget non ha risposto la prima volta: fino ad allora si sa solo cosa c'è nel menu Start.</summary>
    public bool Controllato
    {
        get { lock (chiave) { return controllato; } }
    }

    /// <summary>Da quanto tempo non si chiede a winget.</summary>
    public TimeSpan DallUltimoControllo => TimeSpan.FromMilliseconds(Environment.TickCount64 - ultimoControllo);

    public IReadOnlyList<StatoProgramma> Elenco()
    {
        lock (chiave)
        {
            return [.. catalogo.Tutti.Select(Stato)];
        }
    }

    public IReadOnlyList<Lavoro> Lavori()
    {
        lock (chiave)
        {
            return [.. lavori.Values];
        }
    }

    /// <summary>La voce del menu Start di un programma installato.</summary>
    public VoceMenu? NelMenu(Programma programma)
    {
        lock (chiave)
        {
            return Cerca(programma);
        }
    }

    /// <summary>
    /// Rilegge il menu Start, che è veloce, e poi chiede a winget versioni e aggiornamenti. Winget ci mette qualche secondo:
    /// comincia dai programmi che si vedono, che sono pochi, e poi cerca gli altri.
    /// </summary>
    public async Task Controlla(CancellationToken stop = default)
    {
        await unoAllaVolta.WaitAsync(stop);
        ultimoControllo = Environment.TickCount64;
        try
        {
            LeggiMenu();
            Cambiati?.Invoke();
            var inizio = Stopwatch.StartNew();
            var (visti, altri) = Dividi();
            if (visti.Count > 0)
            {
                await Rileggi(visti, stop);
                Cambiati?.Invoke();
            }
            var primi = inizio.Elapsed;
            await Rileggi(altri, stop);
            lock (chiave)
            {
                (guaio, controllato) = (null, true);
                diario.Scrivi("programmi", $"{pacchetti.Count} installati secondo winget, {pacchetti.Values.Count(p => p.DaAggiornare)} da aggiornare. "
                    + $"{visti.Count} si vedevano già, letti in {primi.TotalSeconds:0.0} secondi; tutti in {inizio.Elapsed.TotalSeconds:0.0}");
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            diario.Scrivi("winget", e);
            lock (chiave)
            {
                (guaio, controllato) = (e is Problema p ? p.Testo : Dico("Winget non risponde. I dettagli sono nel diario: lo apri dalle Impostazioni."), true);
            }
        }
        finally
        {
            unoAllaVolta.Release();
        }
        Cambiati?.Invoke();
    }

    /// <summary>
    /// La finestra è tornata davanti, e intanto la persona può aver installato o tolto qualcosa per conto suo.
    /// Il menu Start si rilegge sempre; a winget si richiede solo se è passata mezz'ora.
    /// </summary>
    public async Task Riguarda()
    {
        if (DallUltimoControllo > TimeSpan.FromMinutes(30))
        {
            await Controlla();
        }
        else if (LeggiMenu())
        {
            Cambiati?.Invoke();
        }
    }

    public void Metti(string id, Cosa cosa)
    {
        if (catalogo.Trova(id) is not { Winget: not null } programma)
        {
            throw new Problema("Questo programma si scarica dal suo sito.");
        }
        Lavoro lavoro;
        lock (chiave)
        {
            if (lavori.TryGetValue(id, out var gia) && gia.InCorso)
            {
                return;
            }
            lavoro = lavori[id] = new Lavoro(id, programma.Nome, cosa, Fase.Attesa);
            freni[id] = new CancellationTokenSource();
        }
        fila.Writer.TryWrite(id);
        Avanza?.Invoke(lavoro);
    }

    public int AggiornaTutti()
    {
        var vecchi = Elenco().Where(s => s.Presenza == Presenza.DaAggiornare && s.Lavoro is not { InCorso: true }).ToList();
        foreach (var stato in vecchi)
        {
            Metti(stato.Id, Cosa.Aggiorna);
        }
        return vecchi.Count;
    }

    public void Annulla(string id)
    {
        lock (chiave)
        {
            freni.GetValueOrDefault(id)?.Cancel();
        }
    }

    /// <summary>Toglie dall'elenco un lavoro finito, quando la persona l'ha visto.</summary>
    public void Scorda(string id)
    {
        lock (chiave)
        {
            if (lavori.TryGetValue(id, out var lavoro) && !lavoro.InCorso)
            {
                lavori.Remove(id);
            }
        }
        Cambiati?.Invoke();
    }

    public void Apri(string id)
    {
        var programma = catalogo.Trova(id) ?? throw new Problema("Questo programma non è nel catalogo.");
        if (programma.Pagina is not null)
        {
            sistema.Apri(Dico(programma.Pagina));
            return;
        }
        LeggiMenu();
        if (NelMenu(programma) is { } voce)
        {
            sistema.Avvia(voce);
        }
        else if (SulDisco(programma) is { } file)
        {
            sistema.AvviaFile(file);
        }
        else
        {
            throw new Problema($"Non trovo {programma.Nome} nel menu Start. Se l'hai appena installato, riprova fra poco.");
        }
    }

    public void Dispose()
    {
        chiusura.Cancel();
        fila.Writer.TryComplete();
    }

    // --- Dentro ---

    private (List<string> Visti, List<string> Altri) Dividi()
    {
        lock (chiave)
        {
            var gruppi = catalogo.Tutti.Where(p => p.Winget is not null).ToLookup(p => pacchetti.ContainsKey(p.Winget!) || SiApre(p), p => p.Winget!);
            return ([.. gruppi[true]], [.. gruppi[false]]);
        }
    }

    /// <summary>Chiede a winget di questi programmi, e lascia com'è quello che si sa degli altri.</summary>
    private async Task Rileggi(IReadOnlyCollection<string> numeri, CancellationToken stop)
    {
        var letti = await winget.Stato(numeri, stop);
        lock (chiave)
        {
            foreach (var numero in numeri)
            {
                if (letti.TryGetValue(numero, out var pacchetto))
                {
                    pacchetti[numero] = pacchetto;
                }
                else
                {
                    pacchetti.Remove(numero);
                }
            }
        }
    }

    private StatoProgramma Stato(Programma programma)
    {
        var lavoro = lavori.GetValueOrDefault(programma.Id);
        if (programma.Pagina is not null)
        {
            return new StatoProgramma(programma.Id, Presenza.Pagina, true) { Lavoro = lavoro };
        }
        var siApre = SiApre(programma);
        var pacchetto = programma.Winget is null ? null : pacchetti.GetValueOrDefault(programma.Winget);
        // Winget riconosce anche chi l'ha installato per conto suo; se non lo conosce resta il menu Start
        var presenza = pacchetto switch
        {
            { DaAggiornare: true } when !programma.DaSolo => Presenza.DaAggiornare,
            not null => Presenza.Presente,
            _ => siApre || tracce.Contains(programma.Id) ? Presenza.Presente : Presenza.Assente,
        };
        return new StatoProgramma(programma.Id, presenza, siApre) { SiToglie = pacchetto is not null, Versione = pacchetto?.Installata, Ultima = pacchetto?.Ultima, Lavoro = lavoro };
    }

    private bool SiApre(Programma programma) => Cerca(programma) is not null || SulDisco(programma) is not null;

    private VoceMenu? Cerca(Programma programma) =>
        programma.Avvio.Select(modello => menu.FirstOrDefault(v => Catalogo.Corrisponde(modello, v.Nome))).FirstOrDefault(v => v is not null);

    private string? SulDisco(Programma programma) =>
        (programma.Comando is null ? null : sistema.Comando(programma.Comando, programma.Winget!)) ?? (programma.File is null ? null : sistema.File(programma.File));

    /// <summary>Rilegge il menu Start, e le tracce di chi nel menu non ci sta. Vero se è cambiato qualcosa.</summary>
    private bool LeggiMenu()
    {
        var letto = sistema.MenuStart();
        var trovate = catalogo.Tutti.Where(p => p.Traccia is not null && sistema.File(p.Traccia) is not null).Select(p => p.Id).ToList();
        lock (chiave)
        {
            var cambiato = !letto.SequenceEqual(menu) || !trovate.SequenceEqual(tracce);
            (menu, tracce) = (letto, trovate);
            return cambiato;
        }
    }

    private async Task Lavora()
    {
        await foreach (var id in fila.Reader.ReadAllAsync())
        {
            CancellationTokenSource freno;
            Lavoro lavoro;
            lock (chiave)
            {
                (freno, lavoro) = (freni[id], lavori[id]);
            }
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(freno.Token, chiusura.Token);
            var fine = await Fai(lavoro, stop.Token);
            Chiudi(fine, !fine.InSospeso);
        }
    }

    private async Task<Lavoro> Fai(Lavoro lavoro, CancellationToken stop)
    {
        var programma = catalogo.Trova(lavoro.Id)!;
        var numero = programma.Winget!;
        var ultimo = 0L;
        var passi = new Subito<Passo>(passo =>
        {
            // Winget racconta ogni pochi millisecondi: alla finestra ne bastano sette al secondo
            var adesso = Environment.TickCount64;
            Lavoro nuovo;
            lock (chiave)
            {
                if (!lavori.TryGetValue(lavoro.Id, out var ora) || !ora.InCorso || (ora.Fase == passo.Fase && ora.Prima == passo.Prima && adesso - ultimo < 140))
                {
                    return;
                }
                ultimo = adesso;
                nuovo = lavori[lavoro.Id] = ora with { Fase = passo.Fase, Fatti = passo.Fatti, Tutti = passo.Tutti, Prima = passo.Prima };
            }
            Avanza?.Invoke(nuovo);
        });
        try
        {
            stop.ThrowIfCancellationRequested();
            diario.Scrivi("winget", $"{lavoro.Cosa} {numero}");
            var riavvio = lavoro.Cosa == Cosa.Togli
                ? await winget.Togli(numero, passi, stop)
                : await winget.Metti(numero, lavoro.Cosa == Cosa.Aggiorna, programma.Cartella, passi, stop);
            var fatto = await Assesta(programma, lavoro.Cosa, stop);
            return lavoro with
            {
                Fase = Fase.Finito,
                InSospeso = !fatto,
                Messaggio = riavvio ? Dico("Per finire, riavvia il PC.") : fatto ? null : lavoro.Cosa switch
                {
                    Cosa.Togli => Dico("Per finire, rispondi nella finestra del suo programma di disinstallazione."),
                    Cosa.Installa => Dico("Per finire, rispondi nella finestra del suo programma di installazione."),
                    _ => Dico("Aggiornato, ma Windows segna ancora la versione di prima. Di solito si sistema quando riapri il programma."),
                },
            };
        }
        catch (OperationCanceledException)
        {
            return lavoro with { Fase = Fase.Annullato };
        }
        catch (Problema p)
        {
            diario.Scrivi("winget", p);
            return lavoro with { Fase = Fase.Fallito, Messaggio = p.Testo };
        }
        catch (Exception e)
        {
            diario.Scrivi("winget", e);
            return lavoro with { Fase = Fase.Fallito, Messaggio = Dico(Storto) };
        }
    }

    private void Chiudi(Lavoro fine, bool fatto)
    {
        lock (chiave)
        {
            lavori[fine.Id] = fine;
        }
        Avanza?.Invoke(fine);
        Cambiati?.Invoke();
        if (fine.Fase == Fase.Finito)
        {
            _ = Task.Run(() => Sorveglia(fine, fatto));
        }
    }

    /// <summary>
    /// Tanti programmi di installazione, e quasi tutti quelli di disinstallazione, tornano subito e finiscono per conto loro:
    /// prima di dire che è fatta si guarda che sia vero.
    /// </summary>
    private async Task<bool> Assesta(Programma programma, Cosa cosa, CancellationToken stop)
    {
        var inizio = Stopwatch.StartNew();
        while (!await Riuscito(programma, cosa, stop))
        {
            if (inizio.Elapsed > Pazienza)
            {
                return false;
            }
            await Task.Delay(1500, stop);
        }
        return true;
    }

    private async Task<bool> Riuscito(Programma programma, Cosa cosa, CancellationToken stop)
    {
        try
        {
            await Rileggi([programma.Winget!], stop);
        }
        catch (Problema)
        {
            // Il lavoro è andato: se adesso winget non risponde lo dirà il prossimo controllo
            return true;
        }
        LeggiMenu();
        lock (chiave)
        {
            var pacchetto = pacchetti.GetValueOrDefault(programma.Winget!);
            return cosa switch
            {
                Cosa.Togli => pacchetto is null,
                Cosa.Installa => pacchetto is not null || SiApre(programma),
                _ => pacchetto is not { DaAggiornare: true },
            };
        }
    }

    /// <summary>
    /// Continua a guardare mentre la fila va avanti. Chi apre una finestra sua aspetta la persona, anche per dieci minuti;
    /// e Windows si accorge di una voce nuova nel menu Start, o di una tolta, solo qualche secondo dopo.
    /// </summary>
    private async Task Sorveglia(Lavoro fine, bool fatto)
    {
        var programma = catalogo.Trova(fine.Id)!;
        for (var giro = 0; giro < (fatto ? 12 : 150); giro++)
        {
            try
            {
                if (fatto)
                {
                    LeggiMenu();
                }
                else if (fatto = await Riuscito(programma, fine.Cosa, chiusura.Token))
                {
                    giro = 0;
                }
                lock (chiave)
                {
                    if (lavori.GetValueOrDefault(fine.Id) != fine)
                    {
                        // Nel frattempo su questo programma è partito altro
                        return;
                    }
                    if (fatto && fine.InSospeso)
                    {
                        fine = lavori[fine.Id] = fine with { InSospeso = false, Messaggio = null };
                    }
                }
                Cambiati?.Invoke();
                if (fatto && Elenco().First(s => s.Id == fine.Id).SiApre != (fine.Cosa == Cosa.Togli))
                {
                    return;
                }
                await Task.Delay(fatto ? 1500 : 4000, chiusura.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
