namespace GamingCenter.Motore;

/// <summary>Una voce del menu Start. Id è quello che Windows usa per aprirla.</summary>
public sealed record VoceMenu(string Nome, string Id);

/// <summary>Il PC in poche parole. Vuoto quello che non si riesce a sapere.</summary>
public sealed record Pc(string Processore, string SchedaVideo, string Driver, int Memoria, string Windows)
{
    /// <summary>nvidia, amd o intel; vuoto se non si sa.</summary>
    public string Marca => SchedaVideo switch
    {
        _ when SchedaVideo.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || SchedaVideo.Contains("GeForce", StringComparison.OrdinalIgnoreCase) => "nvidia",
        _ when SchedaVideo.Contains("AMD", StringComparison.OrdinalIgnoreCase) || SchedaVideo.Contains("Radeon", StringComparison.OrdinalIgnoreCase) => "amd",
        _ when SchedaVideo.Contains("Intel", StringComparison.OrdinalIgnoreCase) => "intel",
        _ => "",
    };
}

/// <summary>
/// Le cartelle della persona in cui giochi e programmi lasciano gli screenshot. Vuote quelle che non ci sono. Catture è quella di
/// Xbox Game Bar, Nvidia quella scelta nella NVIDIA App.
/// </summary>
public sealed record Cartelle(string Documenti, string Immagini, string Video, string Salvataggi, string Catture, string Nvidia);

/// <summary>Quello che si può chiedere a Windows. Sta dietro un'interfaccia perché il resto si possa provare anche senza.</summary>
public interface ISistema
{
    /// <summary>Dove sta Steam, o null se non è installato.</summary>
    string? CartellaSteam { get; }

    /// <summary>Chi è entrato adesso in Steam, 0 se è chiuso.</summary>
    uint AccountSteam { get; }

    /// <summary>Vero se Steam è aperto, anche solo vicino all'orologio.</summary>
    bool SteamAperto { get; }

    /// <summary>Il gioco di Steam acceso in questo momento, 0 se nessuno.</summary>
    int GiocoAcceso { get; }

    Pc Pc { get; }

    IReadOnlyList<VoceMenu> MenuStart();

    void Avvia(VoceMenu voce);

    /// <summary>L'icona vera di un programma installato, in PNG.</summary>
    byte[]? Icona(VoceMenu voce);

    /// <summary>Il file di un programma che winget tiene nella sua cartella, o null se non c'è.</summary>
    string? Comando(string nome, string pacchetto);

    /// <summary>Un percorso con dentro %ProgramFiles% e simili, o null se il file non c'è.</summary>
    string? File(string percorso);

    void AvviaFile(string percorso);

    /// <summary>La versione di un programma, come sta scritta nelle app installate di Windows. Null se non c'è.</summary>
    string? Versione(string nome);

    /// <summary>Un indirizzo: steam://, https://, ms-settings: e simili.</summary>
    void Apri(string indirizzo);

    void ApriCartella(string cartella);

    /// <summary>Apre la cartella di un file, con il file già scelto.</summary>
    void Mostra(string file);

    /// <summary>Chiede alla persona una cartella. Null se ci ripensa.</summary>
    string? ScegliCartella(string domanda);

    Cartelle Cartelle { get; }

    /// <summary>Un'immagine rimpicciolita, in JPEG. Null se Windows non la sa leggere.</summary>
    byte[]? Miniatura(string file, int larga);

    /// <summary>Un'immagine in un formato che una pagina non sa mostrare, tradotta in JPEG a grandezza piena.</summary>
    byte[]? Traduci(string file);

    /// <summary>Cifra per questo utente di Windows: su un altro PC, o per un altro utente, non si legge.</summary>
    byte[] Cifra(byte[] dati);

    byte[] Decifra(byte[] dati);
}

public enum Fase
{
    Attesa,
    Scarico,
    Installo,
    Tolgo,
    Finito,
    Fallito,
    Annullato,
}

/// <summary>A che punto è un'installazione. I byte ci sono solo mentre scarica. Prima è quello che serve al programma e si installa prima di lui.</summary>
public readonly record struct Passo(Fase Fase, long Fatti = 0, long Tutti = 0, string? Prima = null);

/// <summary>Come Progress, ma senza accodare: qui l'ordine conta.</summary>
public sealed class Subito<T>(Action<T> fai) : IProgress<T>
{
    public void Report(T value) => fai(value);
}

/// <summary>Cosa sa winget di un programma installato: la versione, se la conosce, l'ultima uscita, e se vale la pena aggiornare.</summary>
public sealed record Pacchetto(string? Installata, string? Ultima, bool DaAggiornare);

/// <summary>Il gestore dei pacchetti di Windows. Gli errori arrivano come Problema, già in parole semplici.</summary>
public interface IWinget
{
    Task<IReadOnlyDictionary<string, Pacchetto>> Stato(IReadOnlyCollection<string> numeri, CancellationToken stop);

    /// <summary>Installa o aggiorna. La cartella serve solo ai programmi che la vogliono. Vero se per finire va riavviato il PC.</summary>
    Task<bool> Metti(string numero, bool aggiorna, string? cartella, IProgress<Passo> passi, CancellationToken stop);

    Task<bool> Togli(string numero, IProgress<Passo> passi, CancellationToken stop);
}
