using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using static GamingCenter.Motore.Lingua;

namespace GamingCenter.Motore;

/// <summary>Il driver della scheda video di questo PC, e l'ultimo che chi la fa ha pubblicato per lei.</summary>
public sealed record StatoDriver(string Marca, string Scheda, string Installato)
{
    /// <summary>Null finché non si sa.</summary>
    public string? Ultimo { get; init; }

    /// <summary>Quando è uscito, in secondi dal 1970. Zero se non si sa.</summary>
    public long Quando { get; init; }

    public bool Vecchio { get; init; }

    /// <summary>Falso se chi la fa non elenca questa scheda: l'ultimo uscito allora potrebbe non essere per lei.</summary>
    public bool Sicuro { get; init; }

    /// <summary>C'è una pagina a parte che dice cosa cambia.</summary>
    public bool Novita { get; init; }

    /// <summary>L'ultima versione del suo programma, la NVIDIA App o AMD Software.</summary>
    public string? App { get; init; }

    /// <summary>Perché non si sa qual è l'ultimo.</summary>
    public Detto? Guaio { get; init; }
}

/// <summary>
/// Chiede a NVIDIA e ad AMD qual è l'ultimo driver per la scheda di questo PC, con le stesse pagine dei loro siti. Winget i driver non
/// li ha. Qui non si scarica e non si installa niente: si dice cosa è uscito e dove prenderlo.
/// </summary>
public sealed partial class Driver(HttpClient rete, ISistema sistema, Diario diario, string cartella)
{
    private const string CercaNvidia = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup";
    private const string SchedeNvidia = "https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=3";
    private const string NvidiaApp = "https://www.nvidia.com/it-it/software/nvidia-app/";
    private const string DriverNvidia = "https://www.nvidia.com/it-it/drivers/";
    private const string Amd = "https://www.amd.com";
    private const string DriverAmd = Amd + "/en/support/download/drivers.html";

    private static readonly TimeSpan Fresco = TimeSpan.FromHours(6);

    /// <summary>Dopo un tentativo andato male, quanto si aspetta prima di riprovare.</summary>
    public TimeSpan Pazienza { get; init; } = TimeSpan.FromMinutes(5);

    // Le date NVIDIA le manda in italiano, perché la domanda qui sotto è in italiano: vale anche quando la finestra è in inglese
    private static readonly CultureInfo ComeNvidia = CultureInfo.GetCultureInfo("it-IT");

    private readonly SemaphoreSlim unoAllaVolta = new(1, 1);
    private Saputo saputo = Dati.Leggi<Saputo>(Path.Combine(cartella, "driver.json")) ?? new Saputo("");
    private Detto? guaio;
    private string visto = "";
    private long tentato;

    /// <summary>Quello che si è saputo l'ultima volta, e resta sul disco.</summary>
    private sealed record Saputo(string Scheda)
    {
        /// <summary>Come chi fa la scheda la chiama nei suoi indirizzi.</summary>
        public string? Chiave { get; init; }
        public string? Ultimo { get; init; }
        public long Quando { get; init; }
        public string? Pagina { get; init; }
        public string? Novita { get; init; }
        public string? App { get; init; }
        public DateTime Chiesto { get; init; }
    }

    /// <summary>È cambiato qualcosa: va riletto lo stato.</summary>
    public event Action? Cambiato;

    /// <summary>Null se la scheda non è di NVIDIA né di AMD: i driver Intel li trova il suo programma, che sta su winget.</summary>
    public StatoDriver? Stato
    {
        get
        {
            var pc = sistema.Pc;
            if (pc.Marca is not ("nvidia" or "amd"))
            {
                return null;
            }
            var qui = saputo.Scheda == pc.SchedaVideo ? saputo : new Saputo("");
            var sicuro = qui.Chiave is not null;
            return new StatoDriver(pc.Marca, Breve(pc.SchedaVideo), pc.Driver)
            {
                Ultimo = qui.Ultimo,
                Quando = qui.Quando,
                Vecchio = sicuro && PiuVecchio(pc.Driver, qui.Ultimo),
                Sicuro = sicuro,
                Novita = qui.Novita is not null,
                App = qui.App,
                Guaio = qui.Ultimo is not null ? null : guaio ?? (qui.Chiesto == default ? null : Dico($"{Chi(pc)} non ha questa scheda nel suo elenco.")),
            };
        }
    }

    /// <summary>Dove si prende il driver.</summary>
    public string Pagina
    {
        get
        {
            var pagina = (saputo.Scheda == sistema.Pc.SchedaVideo ? saputo.Pagina : null) ?? (sistema.Pc.Marca == "amd" ? DriverAmd : DriverNvidia);
            return InInglese ? pagina.Replace("nvidia.com/it-it/", "nvidia.com/en-us/", StringComparison.Ordinal) : pagina;
        }
    }

    public string? Novita => saputo.Scheda == sistema.Pc.SchedaVideo ? saputo.Novita : null;

    /// <summary>All'avvio: se si è già chiesto da poco non si disturba nessuno.</summary>
    public Task Comincia() => saputo.Scheda == sistema.Pc.SchedaVideo && DateTime.UtcNow - saputo.Chiesto < Fresco ? Task.CompletedTask : Controlla();

    public async Task Controlla(CancellationToken stop = default)
    {
        var pc = sistema.Pc;
        if (pc.Marca is not ("nvidia" or "amd"))
        {
            return;
        }
        await unoAllaVolta.WaitAsync(stop);
        tentato = Environment.TickCount64;
        try
        {
            var gia = saputo.Scheda == pc.SchedaVideo ? saputo : new Saputo(pc.SchedaVideo);
            var nuovo = (pc.Marca == "nvidia" ? await DaNvidia(gia, pc, stop) : await DaAmd(gia, pc, stop)) with { Chiesto = DateTime.UtcNow };
            if (nuovo.Ultimo != gia.Ultimo)
            {
                diario.Scrivi("driver", $"{pc.SchedaVideo}: c'è il {pc.Driver}, l'ultimo è il {nuovo.Ultimo}{(nuovo.Chiave is null ? ", ma chi la fa non elenca questa scheda" : "")}");
            }
            (saputo, guaio) = (nuovo, null);
            Dati.Scrivi(Path.Combine(cartella, "driver.json"), nuovo);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or XmlException or InvalidOperationException or FormatException && !stop.IsCancellationRequested)
        {
            diario.Scrivi("driver", e);
            guaio = Dico($"{Chi(pc)} non risponde, quindi non so qual è l'ultimo.");
        }
        finally
        {
            unoAllaVolta.Release();
        }
        Cambiato?.Invoke();
    }

    /// <summary>
    /// La finestra è tornata davanti: intanto la persona può aver aggiornato il driver. Se quello che si sa è vecchio, o l'ultima volta la
    /// rete non c'era, si richiede.
    /// </summary>
    public async Task Riguarda()
    {
        var adesso = sistema.Pc.Driver;
        if (visto.Length > 0 && visto != adesso)
        {
            Cambiato?.Invoke();
        }
        visto = adesso;
        if (DateTime.UtcNow - saputo.Chiesto >= Fresco && Environment.TickCount64 - tentato > Pazienza.TotalMilliseconds)
        {
            await Controlla();
        }
    }

    private static string Chi(Pc pc) => pc.Marca == "amd" ? "AMD" : "NVIDIA";

    // --- NVIDIA ---

    private async Task<Saputo> DaNvidia(Saputo gia, Pc pc, CancellationToken stop)
    {
        // Serve il numero della serie e quello della scheda, sempre gli stessi: si cercano una volta sola
        var chiave = gia.Chiave ?? Numeri(await rete.GetStringAsync(SchedeNvidia, stop), pc.SchedaVideo);
        var app = await Prova(async () => VersioneApp().Match(await rete.GetStringAsync(NvidiaApp, stop)) is { Success: true } trovata ? trovata.Groups[1].Value : null) ?? gia.App;
        if (chiave is null)
        {
            return gia with { Ultimo = null, Pagina = DriverNvidia, App = app };
        }
        var windows = pc.Windows.Contains("Windows 10", StringComparison.Ordinal) ? 57 : 135;
        var numeri = chiave.Split('/');
        var risposta = JsonNode.Parse(await rete.GetStringAsync($"{CercaNvidia}&psid={numeri[0]}&pfid={numeri[1]}&osID={windows}&languageCode=1040&isWHQL=0&dch=1&sort1=0&numberOfResults=8", stop));
        var usciti = (risposta?["IDS"] as JsonArray ?? []).Select(u => u?["downloadInfo"]).OfType<JsonNode>().Where(u => Dice(u, "IsBeta") != "1").ToList();
        // Fra Game Ready e Studio si guarda il Game Ready: qui si gioca, e i numeri sono gli stessi
        var ultimo = usciti.OrderBy(u => Dice(u, "IsCRD") == "1").ThenByDescending(u => Numero(Dice(u, "Version"))).FirstOrDefault()
            ?? throw new FormatException($"NVIDIA non elenca driver per {pc.SchedaVideo} ({chiave})");
        return gia with
        {
            Chiave = chiave,
            Ultimo = Dice(ultimo, "Version"),
            Quando = DateTime.TryParseExact(Dice(ultimo, "ReleaseDateTime"), "yyyy MMMM d", ComeNvidia, DateTimeStyles.None, out var giorno) ? Mezzogiorno(giorno) : 0,
            Pagina = Dice(ultimo, "DetailsURL") is { Length: > 0 } pagina && pagina.StartsWith("https://www.nvidia.com/", StringComparison.Ordinal) ? pagina : DriverNvidia,
            App = app,
        };

        static string Dice(JsonNode uscito, string cosa) => Uri.UnescapeDataString(uscito[cosa]?.ToString() ?? "");
    }

    /// <summary>I due numeri con cui il sito di NVIDIA chiama una scheda, o null se non la elenca.</summary>
    public static string? Numeri(string elenco, string scheda)
    {
        var schede = XDocument.Parse(elenco).Descendants("LookupValue")
            .Select(v => (Nome: Semplice((string?)v.Element("Name") ?? ""), Numeri: $"{(string?)v.Attribute("ParentID")}/{(string?)v.Element("Value")}"))
            .ToLookup(v => v.Nome, v => v.Numeri);
        return Modi(scheda).Select(nome => schede[nome].FirstOrDefault()).FirstOrDefault(n => n is not null);
    }

    // --- AMD ---

    private async Task<Saputo> DaAmd(Saputo gia, Pc pc, CancellationToken stop)
    {
        if (gia.Chiave is { } nota && await Prova(async () => await rete.GetStringAsync(nota, stop)) is { } pagina && DallaScheda(pagina, pc.Windows) is { } trovato)
        {
            return DiAmd(gia, nota, trovato);
        }
        var tutto = await rete.GetStringAsync(DriverAmd, stop);
        if (Indirizzo(tutto, pc.SchedaVideo) is { } sua && DallaScheda(await rete.GetStringAsync(sua, stop), pc.Windows) is { } suo)
        {
            return DiAmd(gia, sua, suo);
        }
        // Le schede dentro i processori non hanno una pagina loro: si sa solo l'ultimo uscito, che sceglie lui se installarsi
        var ultimo = Minimo().Match(tutto) is { Success: true } m ? m.Groups[1].Value : throw new FormatException("La pagina dei driver di AMD è cambiata");
        return gia with { Chiave = null, Ultimo = ultimo, Quando = 0, Pagina = DriverAmd, Novita = null, App = ultimo };
    }

    private static Saputo DiAmd(Saputo gia, string pagina, (string Versione, long Quando, string? Novita) uscito) =>
        gia with { Chiave = pagina, Pagina = pagina, Ultimo = uscito.Versione, Quando = uscito.Quando, Novita = uscito.Novita, App = uscito.Versione };

    /// <summary>La pagina di una scheda, dall'elenco che AMD mette nella pagina dei driver.</summary>
    public static string? Indirizzo(string elenco, string scheda)
    {
        var schede = Prodotto().Matches(WebUtility.HtmlDecode(elenco)).ToLookup(m => Semplice(m.Groups[2].Value), m => m.Groups[1].Value);
        return Modi(scheda).Select(nome => schede[nome].FirstOrDefault()).FirstOrDefault(i => i is not null);
    }

    /// <summary>L'ultimo driver scritto nella pagina di una scheda, per il Windows giusto.</summary>
    public static (string Versione, long Quando, string? Novita)? DallaScheda(string pagina, string windows)
    {
        var nome = windows.Contains("Windows 10", StringComparison.Ordinal) ? "Windows 10 - 64-Bit" : "Windows 11 - 64-Bit";
        var da = Math.Max(0, pagina.IndexOf(nome, StringComparison.OrdinalIgnoreCase));
        var a = pagina.IndexOf("64-Bit Edition", Math.Min(pagina.Length, da + 60), StringComparison.OrdinalIgnoreCase);
        var parte = a < 0 ? pagina[da..] : pagina[da..a];
        var usciti = Uscito().Matches(parte);
        if ((usciti.FirstOrDefault(m => m.Groups[2].Value.Contains("Recommended", StringComparison.OrdinalIgnoreCase)) ?? usciti.FirstOrDefault()) is not { } ultimo)
        {
            return null;
        }
        var novita = Racconto().Match(parte);
        return (ultimo.Groups[1].Value,
            DateTime.TryParseExact(ultimo.Groups[3].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var giorno) ? Mezzogiorno(giorno) : 0,
            novita.Success ? Amd + novita.Groups[1].Value : null);
    }

    // --- Nomi e numeri ---

    /// <summary>Come la chiama chi ce l'ha: "GeForce RTX 4090", "Radeon RX 7900 XTX".</summary>
    public static string Breve(string scheda) => Marchio().Replace(scheda, "").Trim();

    /// <summary>Windows e il sito della marca scrivono lo stesso nome in modi diversi: "AMD Radeon(TM) RX 6600M" e "AMD Radeon™ RX 6600M".</summary>
    private static string Semplice(string scheda) =>
        string.Join(' ', Catalogo.Semplice(Sigla().Replace(scheda, " ")).Split(' ').Where(p => p is not ("nvidia" or "amd" or "ati" or "graphics" or "series")));

    private static IEnumerable<string> Modi(string scheda)
    {
        var nome = Semplice(scheda);
        // Per NVIDIA "GTX 1060 6GB" e "GTX 1650 with Max-Q Design" sono la GTX 1060 e la GTX 1650
        return new[] { nome, Coda().Replace(nome, "") }.Where(n => n.Length > 0).Distinct();
    }

    /// <summary>Senza AMD Software si sa solo il numero interno di Windows, come 32.0.21025.1024: con 26.12.1 non si confronta.</summary>
    public static bool PiuVecchio(string installato, string? ultimo) =>
        Numero(installato) is { Revision: < 0 } mio && Numero(ultimo) is { } suo && mio < suo;

    private static Version? Numero(string? testo) => Version.TryParse(testo, out var versione) ? versione : null;

    private static long Mezzogiorno(DateTime giorno) => new DateTimeOffset(giorno.Date.AddHours(12), TimeSpan.Zero).ToUnixTimeSeconds();

    private static async Task<string?> Prova(Func<Task<string?>> cosa)
    {
        try
        {
            return await cosa();
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"NVIDIA_app_v(\d+(?:\.\d+)+)_x64\.exe", RegexOptions.IgnoreCase)]
    private static partial Regex VersioneApp();

    [GeneratedRegex(@"amd-software-adrenalin-edition-(\d+\.\d+\.\d+)-minimalsetup-\d+_web\.exe")]
    private static partial Regex Minimo();

    [GeneratedRegex(@"\{""url"":""(https://www\.amd\.com/[^""]+/graphics/[^""]+)"",""title"":""([^""]+)""")]
    private static partial Regex Prodotto();

    [GeneratedRegex(@"Revision Number</strong>\s*<p>\s*Adrenalin\s+(\d+\.\d+\.\d+)([^<]*)</p>.*?Release Date</strong>\s*<p>\s*(\d{4}-\d{2}-\d{2})", RegexOptions.Singleline)]
    private static partial Regex Uscito();

    [GeneratedRegex(@"href=""(/en/resources/support-articles/release-notes/RN-RAD-WIN[^""]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex Racconto();

    [GeneratedRegex(@"^(NVIDIA|AMD|ATI)\s+|\((TM|R)\)|™|®", RegexOptions.IgnoreCase)]
    private static partial Regex Marchio();

    [GeneratedRegex(@"\((TM|R)\)", RegexOptions.IgnoreCase)]
    private static partial Regex Sigla();

    [GeneratedRegex(@" \d+ ?gb$| with max q design$")]
    private static partial Regex Coda();
}
