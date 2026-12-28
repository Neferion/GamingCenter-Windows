using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using static GamingCenter.Motore.Lingua;

namespace GamingCenter.Motore;

/// <summary>Uno screenshot. La pagina lo chiede con la sua chiave: il percorso non esce da qui. Da dice chi l'ha salvato.</summary>
public sealed record Cattura(string Chiave, long Quando, string Da)
{
    [JsonIgnore]
    public string File { get; init; } = "";
}

/// <summary>Gli screenshot di un gioco, dal più recente. Gioco è il numero di Steam, o 0 se Steam non lo conosce.</summary>
public sealed record Album(string Chiave, int Gioco, string Nome, IReadOnlyList<Cattura> Catture);

/// <summary>
/// Gli screenshot della persona, messi per gioco. Si cercano dove li lasciano Steam, la NVIDIA App, AMD, Xbox Game Bar e i giochi stessi,
/// più le cartelle che la persona aggiunge. Si legge e basta.
/// </summary>
public sealed partial class Catture(Giochi giochi, Negozio negozio, ISistema sistema)
{
    /// <summary>Dove finiscono quelli di cui non si capisce il gioco.</summary>
    public const string SenzaGioco = "Altri screenshot";

    /// <summary>Quelli salvati dal gioco stesso, dove è installato.</summary>
    public const string DelGioco = "Cartella del gioco";

    /// <summary>Il formato HDR di Windows, che le pagine non sanno mostrare.</summary>
    public const string Hdr = ".jxr";

    private static readonly HashSet<string> Immagini = new([".jpg", ".jpeg", ".png", ".webp", ".avif", ".bmp", Hdr], StringComparer.OrdinalIgnoreCase);
    private static readonly StringComparer Percorsi = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private readonly ConcurrentDictionary<string, string> trovati = new();

    /// <summary>Il file di uno screenshot già elencato, o null: dalla pagina non si arriva a nessun altro file.</summary>
    public string? File(string chiave) => trovati.GetValueOrDefault(chiave);

    /// <summary>Tutti gli album, da quello con lo screenshot più recente. Altre sono le cartelle aggiunte dalla persona.</summary>
    public async Task<IReadOnlyList<Album>> Leggi(IReadOnlyCollection<string> altre)
    {
        var steam = giochi.Steam;
        var installati = steam?.Installati().ToDictionary(g => g.Id, g => g.Cartella) ?? [];
        var miei = giochi.Elenco().Giochi.ToDictionary(g => g.Id, g => g.Nome);
        var nomi = new Nomi(miei.Select(g => (g.Key, g.Value, Path.GetFileName(installati.GetValueOrDefault(g.Key)))));
        var cesta = new Cesta();
        if (steam?.Chi(sistema.AccountSteam) is { } persona)
        {
            DaSteam(steam, persona, cesta);
        }
        DaiProgrammi(altre, nomi, cesta);
        DaiGiochi(installati, nomi, cesta);

        // Di un gioco tolto dalla libreria restano gli screenshot, ma il nome lo sa solo il negozio
        var ignoti = cesta.Mucchi.Select(m => m.Gioco).Where(g => g > 0 && !miei.ContainsKey(g)).ToList();
        var schede = ignoti.Count > 0 ? await negozio.Articoli(ignoti) : new Dictionary<int, Articolo>();
        var album = cesta.Mucchi.Select(m => new Album(
            m.Gioco > 0 ? m.Gioco.ToString(CultureInfo.InvariantCulture) : "x" + Impronta(m.Nome)[..10],
            m.Gioco,
            m.Gioco > 0 ? miei.GetValueOrDefault(m.Gioco) ?? schede.GetValueOrDefault(m.Gioco)?.Nome ?? Dico($"Gioco {m.Gioco}") : m.Nome == SenzaGioco ? Dico(SenzaGioco) : m.Nome,
            Ordina(m.File))).ToList();
        foreach (var cattura in album.SelectMany(a => a.Catture))
        {
            trovati[cattura.Chiave] = cattura.File;
        }
        return [.. album.OrderByDescending(a => a.Catture[0].Quando)];
    }

    /// <summary>Come si chiama il posto da cui vengono: le cartelle di Windows nella lingua della persona, le altre con il loro nome.</summary>
    public static Detto Posto(string da) => da switch
    {
        "Video" => Dico("Video"),
        "Immagini" => Dico("Immagini"),
        "Documenti" => Dico("Documenti"),
        "Partite salvate" => Dico("Partite salvate"),
        DelGioco => Dico(DelGioco),
        _ => Detto.Nome(da),
    };

    // --- Dove si cerca ---

    private static void DaSteam(Steam steam, Persona persona, Cesta cesta)
    {
        // Chi tiene anche la copia a piena qualità ha ogni screenshot due volte: si mostra quella
        var copiati = new HashSet<(int, string)>();
        if (steam.CopiaScreenshot(persona) is { } copia)
        {
            foreach (var file in Dentro(copia).Concat(Sotto(copia).Where(c => int.TryParse(c.Name, out _)).SelectMany(c => Dentro(Path.Combine(c.FullName, "screenshots")))))
            {
                if (ConNumero().Match(file.Name) is { Success: true } nome && int.TryParse(nome.Groups[1].Value, out var gioco))
                {
                    copiati.Add((gioco, nome.Groups[2].Value));
                    cesta.Metti(file, "Steam", gioco);
                }
            }
        }
        foreach (var cartella in Sotto(steam.Screenshot(persona)))
        {
            // I programmi aggiunti a mano a Steam hanno numeri enormi, e il loro nome qui non c'è
            var gioco = int.TryParse(cartella.Name, out var numero) ? numero : 0;
            foreach (var file in Dentro(Path.Combine(cartella.FullName, "screenshots")))
            {
                if (!copiati.Contains((gioco, Path.GetFileNameWithoutExtension(file.Name))))
                {
                    cesta.Metti(file, "Steam", gioco);
                }
            }
        }
    }

    /// <summary>I programmi che catturano lo schermo fanno una cartella per gioco, o mettono il nome del gioco nel nome del file.</summary>
    private void DaiProgrammi(IEnumerable<string> altre, Nomi nomi, Cesta cesta)
    {
        var radici = Radici(altre).Where(r => r.Dove.Length > 0).DistinctBy(r => r.Dove, Percorsi).ToList();
        var note = radici.Select(r => r.Dove).ToHashSet(Percorsi);
        foreach (var (dove, da, diTutti) in radici)
        {
            foreach (var cartella in Sotto(dove).Where(c => !note.Contains(c.FullName)))
            {
                var gioco = nomi.Di(cartella.Name);
                if (gioco > 0 || !diTutti)
                {
                    cesta.Metti(Dentro(cartella.FullName, 1), da, gioco, cartella.Name);
                }
            }
            foreach (var file in diTutti ? [] : Dentro(dove))
            {
                cesta.Metti(file, da, nomi.DiFile(file.Name));
            }
        }
    }

    /// <summary>In Video e Immagini ci sono anche le vacanze: sono di tutti, e lì passano solo le cartelle che si chiamano come un gioco.</summary>
    private IEnumerable<(string Dove, string Da, bool DiTutti)> Radici(IEnumerable<string> altre)
    {
        var sue = sistema.Cartelle;
        yield return (sue.Video, "Video", true);
        yield return (sue.Immagini, "Immagini", true);
        yield return (Unisci(sue.Video, "NVIDIA"), "NVIDIA", false);
        yield return (Pulita(sue.Nvidia), "NVIDIA", false);
        yield return (Unisci(sue.Video, "Radeon ReLive"), "AMD", false);
        yield return (Pulita(sue.Catture), "Xbox Game Bar", false);
        foreach (var altra in altre.Select(Pulita))
        {
            yield return (altra, Path.GetFileName(altra) is { Length: > 0 } nome ? nome : altra, false);
        }
    }

    /// <summary>Tanti giochi hanno un tasto loro, e una cartella loro: accanto ai salvataggi o dove sono installati.</summary>
    private void DaiGiochi(IReadOnlyDictionary<int, string> installati, Nomi nomi, Cesta cesta)
    {
        var sue = sistema.Cartelle;
        foreach (var (dove, da) in new[] { (Unisci(sue.Documenti, "My Games"), "Documenti"), (sue.Documenti, "Documenti"), (sue.Salvataggi, "Partite salvate") })
        {
            foreach (var cartella in Sotto(dove))
            {
                if (nomi.Di(cartella.Name) is > 0 and var gioco)
                {
                    cesta.Metti(Sotto(cartella.FullName, 2).Where(c => DaScreenshot().IsMatch(c.Name)).SelectMany(c => Dentro(c.FullName)), da, gioco);
                }
            }
        }
        foreach (var (gioco, cartella) in installati)
        {
            cesta.Metti(Sotto(cartella).Where(c => DaScreenshot().IsMatch(c.Name)).SelectMany(c => Dentro(c.FullName)), DelGioco, gioco);
        }
    }

    // --- Attrezzi ---

    private static string Unisci(string dove, string cosa) => dove.Length == 0 ? "" : Path.Combine(dove, cosa);

    private static string Pulita(string dove) => Path.TrimEndingDirectorySeparator(dove);

    private static EnumerationOptions Fino(int quanto) => new() { IgnoreInaccessible = true, RecurseSubdirectories = quanto > 0, MaxRecursionDepth = quanto };

    private static IEnumerable<DirectoryInfo> Sotto(string dove, int quanto = 1) =>
        Elenca(dove, d => d.EnumerateDirectories("*", Fino(quanto - 1)));

    private static IEnumerable<FileInfo> Dentro(string dove, int quanto = 0) =>
        Elenca(dove, d => d.EnumerateFiles("*", Fino(quanto))).Where(f => Immagini.Contains(f.Extension) && f.Length > 0);

    private static List<T> Elenca<T>(string dove, Func<DirectoryInfo, IEnumerable<T>> cosa)
    {
        try
        {
            return dove.Length > 0 && Directory.Exists(dove) ? [.. cosa(new DirectoryInfo(dove))] : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static List<Cattura> Ordina(IEnumerable<(FileInfo File, string Da)> file) =>
    [
        // In HDR certi programmi salvano due file con lo stesso nome: basta quello che si vede dappertutto
        .. file.GroupBy(f => Path.ChangeExtension(f.File.FullName, null), Percorsi)
            .SelectMany(g => g.Count() > 1 ? g.Where(f => !f.File.Extension.Equals(Hdr, StringComparison.OrdinalIgnoreCase)) : g)
            .Select(f => new Cattura(Impronta($"{f.File.FullName}|{f.File.LastWriteTimeUtc.Ticks}"), new DateTimeOffset(f.File.LastWriteTimeUtc).ToUnixTimeSeconds(), f.Da) { File = f.File.FullName })
            .OrderByDescending(c => c.Quando).ThenByDescending(c => c.File, StringComparer.Ordinal),
    ];

    private static string Impronta(string testo) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(testo)))[..24];

    [GeneratedRegex(@"^(\d+)_(\d{14}_\d+)\.")]
    private static partial Regex ConNumero();

    [GeneratedRegex(@"^(screen[ _-]?shots?|screens|captures|photos|photo[ _-]?mode)$", RegexOptions.IgnoreCase)]
    private static partial Regex DaScreenshot();

    /// <summary>Quello che si è trovato finora, un mucchio per gioco. Allo stesso file si può arrivare da due strade: conta una volta.</summary>
    private sealed class Cesta
    {
        private readonly HashSet<string> visti = new(Percorsi);
        private readonly Dictionary<(int, string), List<(FileInfo, string)>> mucchi = [];

        public IEnumerable<(int Gioco, string Nome, List<(FileInfo File, string Da)> File)> Mucchi => mucchi.Select(m => (m.Key.Item1, m.Key.Item2, m.Value));

        public void Metti(FileInfo file, string da, int gioco, string nome = SenzaGioco)
        {
            if (!visti.Add(file.FullName))
            {
                return;
            }
            var chi = (gioco, gioco > 0 ? "" : nome);
            if (!mucchi.TryGetValue(chi, out var mucchio))
            {
                mucchi[chi] = mucchio = [];
            }
            mucchio.Add((file, da));
        }

        public void Metti(IEnumerable<FileInfo> file, string da, int gioco, string nome = SenzaGioco)
        {
            foreach (var f in file)
            {
                Metti(f, da, gioco, nome);
            }
        }
    }
}
