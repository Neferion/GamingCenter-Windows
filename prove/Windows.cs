using GamingCenter.Motore;

namespace GamingCenter.Prove;

/// <summary>Un Windows finto, con il menu Start che si scrive a mano.</summary>
internal sealed class Windows(string? steam = null) : ISistema
{
    public List<string> Menu { get; } = [];
    public List<string> Mostrati { get; } = [];
    public string? CartellaSteam => steam;
    public uint AccountSteam => 0;
    public bool SteamAperto { get; set; }
    public int GiocoAcceso { get; set; }
    public Pc Pc { get; set; } = new("", "", "", 0, "");
    public List<string> File { get; } = [];
    public Dictionary<string, string> Versioni { get; } = [];
    public Cartelle Cartelle { get; set; } = new("", "", "", "", "", "");

    public IReadOnlyList<VoceMenu> MenuStart() => [.. Menu.Select(n => new VoceMenu(n, n))];

    public void Avvia(VoceMenu voce)
    {
    }

    public byte[]? Icona(VoceMenu voce) => null;

    public string? Comando(string nome, string pacchetto) => null;

    string? ISistema.File(string percorso) => File.Contains(percorso) ? percorso : null;

    public string? Versione(string nome) => Versioni.GetValueOrDefault(nome);

    public void AvviaFile(string percorso)
    {
    }

    public void Apri(string indirizzo)
    {
    }

    public void ApriCartella(string cartella)
    {
    }

    public void Mostra(string file) => Mostrati.Add(file);

    public string? ScegliCartella(string domanda) => null;

    public byte[]? Miniatura(string file, int larga) => null;

    public byte[]? Traduci(string file) => [0xFF, 0xD8, 0xFF, 0xE0];

    public byte[] Cifra(byte[] dati) => dati;

    public byte[] Decifra(byte[] dati) => dati;
}

internal sealed class Winget : IWinget
{
    public Dictionary<string, Pacchetto> Installati { get; } = [];
    public List<string> Fatti { get; } = [];
    public TaskCompletionSource? Freno { get; set; }
    public string? Guasto { get; set; }
    public string? Muto { get; set; }

    /// <summary>Quello che serve ai programmi, e si installa prima di loro.</summary>
    public string? Prima { get; set; }

    /// <summary>Il programma di disinstallazione torna subito, e finisce dopo.</summary>
    public bool Lento { get; set; }

    public Task<IReadOnlyDictionary<string, Pacchetto>> Stato(IReadOnlyCollection<string> numeri, CancellationToken stop) =>
        Muto is null ? Task.FromResult<IReadOnlyDictionary<string, Pacchetto>>(new Dictionary<string, Pacchetto>(Installati)) : throw new Problema(Muto);

    public async Task<bool> Metti(string numero, bool aggiorna, string? cartella, IProgress<Passo> passi, CancellationToken stop)
    {
        if (Prima is not null)
        {
            passi.Report(new Passo(Fase.Installo, Prima: Prima));
        }
        passi.Report(new Passo(Fase.Scarico, 1, 2));
        await (Freno?.Task ?? Task.CompletedTask);
        if (Guasto is not null)
        {
            throw new Problema(Guasto);
        }
        Fatti.Add($"{(aggiorna ? "aggiorna" : "installa")} {numero}");
        Installati[numero] = new Pacchetto("9.9", "9.9", false);
        return false;
    }

    public Task<bool> Togli(string numero, IProgress<Passo> passi, CancellationToken stop)
    {
        Fatti.Add($"togli {numero}");
        if (!Lento)
        {
            Installati.Remove(numero);
        }
        return Task.FromResult(false);
    }
}

internal static class Attesa
{
    /// <summary>Cancella la cartella di una prova. Chi lavorava in sottofondo può star scrivendo l'ultimo file proprio adesso.</summary>
    public static void Butta(string cartella)
    {
        for (var giro = 0; ; giro++)
        {
            try
            {
                Directory.Delete(cartella, true);
                return;
            }
            catch (IOException) when (giro < 40)
            {
                Thread.Sleep(50);
            }
        }
    }

    public static async Task Finche(Func<bool> vero)
    {
        for (var giro = 0; giro < 300; giro++)
        {
            if (vero())
            {
                return;
            }
            await Task.Delay(50);
        }
        Assert.Fail("Ho aspettato quindici secondi per niente.");
    }
}
