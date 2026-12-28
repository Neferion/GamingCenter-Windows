using GamingCenter.Motore;

namespace GamingCenter.Prove;

public class ProveCatalogo
{
    private static readonly Catalogo Catalogo = Catalogo.Carica();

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
