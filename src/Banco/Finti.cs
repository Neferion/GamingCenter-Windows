using GamingCenter.Motore;

namespace GamingCenter.Banco;

/// <summary>Un Windows finto: ricorda cosa gli si chiede, e il menu Start si riempie quando si installa qualcosa.</summary>
public sealed class SistemaFinto(string? steam, Catalogo catalogo) : ISistema
{
    private readonly HashSet<string> nelMenu = ["discord", "obs", "nvidia", "claude", "xbox"];

    public string? CartellaSteam { get; set; } = steam;
    public uint AccountSteam => 0;
    public bool SteamAperto { get; set; }
    public int GiocoAcceso { get; set; }
    public List<string> Aperti { get; } = [];

    public Pc Pc { get; set; } = new("AMD Ryzen 9 7950X3D", "NVIDIA GeForce RTX 4090", "610.47", 64, "Windows 11");

    public void Installa(string id) => nelMenu.Add(id);

    public void Togli(string id) => nelMenu.Remove(id);

    public bool Ha(string id) => nelMenu.Contains(id);

    public IReadOnlyList<VoceMenu> MenuStart() =>
        [.. nelMenu.Select(catalogo.Trova).OfType<Programma>().Where(p => p.Avvio.Length > 0).Select(p => new VoceMenu(p.Avvio[0].TrimEnd('*'), p.Id))];

    public void Avvia(VoceMenu voce) => Segna($"avvia {voce.Id}");

    public byte[]? Icona(VoceMenu voce) => null;

    public string? Comando(string nome, string pacchetto) => null;

    public string? File(string percorso) => null;

    public void AvviaFile(string percorso) => Segna($"file {percorso}");

    public string? Versione(string nome) => nome == "NVIDIA app" && nelMenu.Contains("nvidia") ? "11.0.7.180" : null;

    public void Apri(string indirizzo)
    {
        Segna($"apri {indirizzo}");
        if (indirizzo.StartsWith("steam://rungameid/", StringComparison.Ordinal))
        {
            GiocoAcceso = int.Parse(indirizzo[18..]);
        }
    }

    public void ApriCartella(string cartella) => Segna($"cartella {cartella}");

    public void Mostra(string file) => Segna($"mostra {file}");

    public string? ScegliCartella(string domanda) => In("altre");

    public Cartelle Cartelle => new(In("documenti"), In("immagini"), In("video"), "", In("video/Captures"), "");

    public byte[]? Miniatura(string file, int larga) => null;

    public byte[]? Traduci(string file) => null;

    private string In(string dove) => CartellaSteam is null ? "" : Path.Combine(CartellaSteam, "casa", dove);

    public byte[] Cifra(byte[] dati) => [.. dati.Select(b => (byte)(b ^ 0x5a))];

    public byte[] Decifra(byte[] dati) => Cifra(dati);

    private void Segna(string cosa)
    {
        Aperti.Add(cosa);
        Console.WriteLine($"  · {cosa}");
    }
}

public sealed class WingetFinto(SistemaFinto sistema, Catalogo catalogo) : IWinget
{
    private readonly HashSet<string> vecchi = ["claude", "discord", "obs"];

    /// <summary>Se non è null, winget risponde sempre così.</summary>
    public string? Guasto { get; set; }

    public async Task<IReadOnlyDictionary<string, Pacchetto>> Stato(IReadOnlyCollection<string> numeri, CancellationToken stop)
    {
        await Task.Delay(900, stop);
        if (Guasto is not null)
        {
            throw new Problema(Guasto);
        }
        return catalogo.Tutti.Where(p => p.Winget is not null && sistema.Ha(p.Id))
            .ToDictionary(p => p.Winget!, p => new Pacchetto(vecchi.Contains(p.Id) ? "1.4.2" : "2.0.1", "2.0.1", vecchi.Contains(p.Id)));
    }

    public async Task<bool> Metti(string numero, bool aggiorna, string? cartella, IProgress<Passo> passi, CancellationToken stop)
    {
        var programma = catalogo.Tutti.First(p => p.Winget == numero);
        if (programma.Id == "nordvpn")
        {
            await Uno(passi, "Microsoft .NET Windows Desktop Runtime 8.0", stop);
        }
        await Uno(passi, null, stop);
        if (programma.Id == "teamspeak")
        {
            throw new Problema($"Il suo programma di installazione si è fermato con l'errore {1603}. Riavvia il PC e riprova, oppure scaricalo dal suo sito.");
        }
        sistema.Installa(programma.Id);
        vecchi.Remove(programma.Id);
        return programma.Id == "sunshine";
    }

    private static async Task Uno(IProgress<Passo> passi, string? prima, CancellationToken stop)
    {
        const long tutti = 96_000_000;
        for (long fatti = 0; fatti < tutti; fatti += 3_200_000)
        {
            passi.Report(new Passo(Fase.Scarico, fatti, tutti, prima));
            await Task.Delay(90, stop);
        }
        passi.Report(new Passo(Fase.Installo, Prima: prima));
        await Task.Delay(1600, stop);
    }

    public async Task<bool> Togli(string numero, IProgress<Passo> passi, CancellationToken stop)
    {
        passi.Report(new Passo(Fase.Tolgo));
        await Task.Delay(1500, stop);
        sistema.Togli(catalogo.Tutti.First(p => p.Winget == numero).Id);
        return false;
    }
}
