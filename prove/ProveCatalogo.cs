using System.Text.Json;
using System.Text.RegularExpressions;
using GamingCenter.Motore;

namespace GamingCenter.Prove;

public class ProveCatalogo
{
    private static readonly Catalogo Catalogo = Catalogo.Carica("IT");

    private static string Leggi(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../..", file));

    [Fact]
    public void Ogni_voce_e_completa()
    {
        Assert.Equal(["negozi", "mod", "strumenti", "emulatori", "cloud", "ia"], Catalogo.Sezioni.Select(s => s.Id));
        Assert.All(Catalogo.Tutti, p =>
        {
            Assert.Matches("^[a-z0-9]+$", p.Id);
            Assert.EndsWith(".", p.Testo);
            Assert.StartsWith("https://", p.Sito);
            Assert.True(p.Guida is null || p.Guida.StartsWith("https://", StringComparison.Ordinal), p.Id);
            Assert.True(p.Logo is null || p.Logo.StartsWith("https://", StringComparison.Ordinal), p.Id);
            // O si installa, o si apre nel browser, o si scarica dal sito: chi si installa deve potersi anche aprire, o almeno riconoscere
            Assert.True(p.Pagina is not null || p.Avvio.Length > 0 || p.Traccia is not null, p.Id);
            Assert.True(p.Winget is null || p.Winget.Contains('.'), p.Id);
        });
        Assert.Equal(Catalogo.Tutti.Count(), Catalogo.Tutti.Select(p => p.Id).Distinct().Count());
        var winget = Catalogo.Tutti.Select(p => p.Winget).OfType<string>().ToList();
        Assert.Equal(winget.Count, winget.Distinct().Count());
    }

    [Theory]
    [InlineData("IT", "RiotGames.LeagueOfLegends.EUW", "RiotGames.Valorant.EU")]
    [InlineData("US", "RiotGames.LeagueOfLegends.NA", "RiotGames.Valorant.NA")]
    [InlineData("PL", "RiotGames.LeagueOfLegends.EUNE", "RiotGames.Valorant.EU")]
    [InlineData("AU", "RiotGames.LeagueOfLegends.OC1", "RiotGames.Valorant.AP")]
    public void I_giochi_di_riot_arrivano_dalla_regione_giusta(string paese, string lol, string valorant)
    {
        var qui = Catalogo.Carica(paese);
        Assert.Equal((lol, valorant), (qui.Trova("lol")!.Winget, qui.Trova("valorant")!.Winget));
    }

    /// <summary>Il numero sta in tre posti. Se uno resta indietro, il programma dice che è uscita una versione nuova anche a chi ce l'ha già.</summary>
    [Fact]
    public void La_versione_e_scritta_uguale_dappertutto()
    {
        Assert.Contains($"<Version>{Centro.Versione}</Version>", Leggi("Directory.Build.props"), StringComparison.Ordinal);
        var completa = string.Join('.', $"{Centro.Versione}.0.0".Split('.').Take(4));
        Assert.Contains($"version=\"{completa}\"", Leggi("src/App/app.manifest"), StringComparison.Ordinal);
    }

    /// <summary>I due changelog raccontano le stesse versioni, dall'ultima alla prima, e nessuna uscita ne resta fuori.</summary>
    [Fact]
    public void Il_changelog_arriva_a_questa_versione_nelle_due_lingue()
    {
        static List<string> Versioni(string file) => [.. Regex.Matches(Leggi(file), @"^## (\S+) \(", RegexOptions.Multiline).Select(m => m.Groups[1].Value)];
        var versioni = Versioni("CHANGELOG.md");
        Assert.Equal(versioni, Versioni("CHANGELOG.it.md"));
        Assert.Equal(versioni.OrderByDescending(Version.Parse), versioni);
        Assert.Equal((Centro.Versione, "0.1"), (versioni[0], versioni[^1]));
        Assert.All(Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "../../../../novita"), "*.md"), n => Assert.Contains(Path.GetFileNameWithoutExtension(n), versioni));
    }

    /// <summary>Chi aggiunge un programma legge lì cosa vuol dire ogni campo. Se ne nasce uno nuovo, va spiegato nelle due lingue.</summary>
    [Theory]
    [InlineData("CONTRIBUTING.it.md")]
    [InlineData("CONTRIBUTING.md")]
    public void Le_guide_spiegano_tutti_i_campi(string guida)
    {
        var tabella = Leggi(guida).Split("| --- | --- |")[^1];
        var spiegati = Regex.Matches(tabella, @"^\| `(\w+)` \|", RegexOptions.Multiline).Select(m => m.Groups[1].Value);
        Assert.Equal(typeof(Programma).GetProperties().Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name)).Order(), spiegati.Order());
    }

    [Fact]
    public void Un_paese_non_ha_due_regioni() => Assert.All(Catalogo.Tutti.Where(p => p.Regioni is not null), p =>
    {
        var paesi = p.Regioni!.Values.SelectMany(r => r.Split(' ')).ToList();
        Assert.Equal(paesi.Count, paesi.Distinct().Count());
        Assert.All(paesi, paese => Assert.Matches("^[A-Z]{2}$", paese));
    });

    [Theory]
    [InlineData("fortnite", "epic")]
    [InlineData("WoW", "battlenet")]
    [InlineData("gta", "rockstar")]
    [InlineData("ff14", "xivlauncher")]
    [InlineData("act", "act")]
    [InlineData("cactbot", "act")]
    [InlineData("addon", "curseforge")]
    [InlineData("aion 2", "purple")]
    [InlineData("dps meter aion", "npcap")]
    [InlineData("scs killer", "scskiller")]
    [InlineData("nexus", "vortex")]
    [InlineData("vpn", "protonvpn")]
    [InlineData("ping", "exitlag")]
    [InlineData("copilot", "copilot")]
    [InlineData("steam", "steam")]
    [InlineData("disc", "discord")]
    [InlineData("chatgpt", "chatgpt")]
    [InlineData("ps2", "pcsx2")]
    [InlineData("driver nvidia", "nvidia")]
    [InlineData("dlss 5", "dlss5swapper")]
    [InlineData("power toys", "powertoys")]
    [InlineData("damage meter", "act")]
    [InlineData("keyboard lights", "ghub")]
    [InlineData("ps2 emulator", "pcsx2")]
    [InlineData("bulk", "powertoys")]
    public void La_ricerca_porta_al_programma_giusto(string cerco, string atteso) =>
        Assert.Equal(atteso, Catalogo.Cerca(cerco)[0].Id);

    [Fact]
    public void La_ricerca_vuota_o_senza_risultati_non_inventa()
    {
        Assert.Empty(Catalogo.Cerca("  "));
        Assert.Empty(Catalogo.Cerca("zzzz"));
        Assert.Contains("geforcenow", Catalogo.Cerca("fortnite").Select(p => p.Id));
    }

    [Theory]
    [InlineData("OBS Studio*", "OBS Studio (64bit)", true)]
    [InlineData("OBS Studio*", "OBS Studio", true)]
    [InlineData("Steam", "Steam Support Center", false)]
    [InlineData("steam", "Steam", true)]
    [InlineData("PS*Remote*", "PS Remote Play", true)]
    [InlineData("Intel*Driver*", "Intel® Driver & Support Assistant", true)]
    [InlineData("Intel*Driver*", "Intel Graphics", false)]
    public void Riconosce_i_nomi_del_menu_start(string modello, string nome, bool atteso) =>
        Assert.Equal(atteso, Catalogo.Corrisponde(modello, nome));

    [Theory]
    [InlineData("Baldur's Gate™ 3", "baldurs gate 3")]
    [InlineData("  Città: PERDUTA ", "citta perduta")]
    public void Semplifica_i_nomi(string nome, string atteso) => Assert.Equal(atteso, Catalogo.Semplice(nome));
}
