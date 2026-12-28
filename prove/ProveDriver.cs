using System.Collections.Concurrent;
using System.Net;
using GamingCenter.Motore;

namespace GamingCenter.Prove;

/// <summary>I driver: trovare la scheda negli elenchi di NVIDIA e di AMD, e non dare falsi allarmi.</summary>
public sealed class ProveDriver : IDisposable
{
    // Pezzi delle pagine vere, prese il 28 dicembre 2026
    private const string Schede = """
        <?xml version="1.0" encoding="UTF-8"?><LookupValueSearch><LookupValues>
        <LookupValue ParentID="127"><Name>NVIDIA GeForce RTX 4090 D</Name><Value>1036</Value></LookupValue>
        <LookupValue ParentID="127"><Name>NVIDIA GeForce RTX 4090</Name><Value>995</Value></LookupValue>
        <LookupValue ParentID="129"><Name>GeForce RTX 4070 Laptop GPU</Name><Value>1006</Value></LookupValue>
        <LookupValue ParentID="101"><Name>GeForce GTX 1060</Name><Value>817</Value></LookupValue>
        <LookupValue ParentID="102"><Name>GeForce GTX 1060</Name><Value>821</Value></LookupValue>
        <LookupValue ParentID="112"><Name>GeForce GTX 1650</Name><Value>897</Value></LookupValue>
        <LookupValue ParentID="119"><Name>RTX A2000 12GB</Name><Value>1057</Value></LookupValue>
        </LookupValues></LookupValueSearch>
        """;

    private const string Usciti = """
        {"Success":"2","IDS":[
        {"downloadInfo":{"Name":"Driver%20NVIDIA%20Studio","Version":"621.52","ReleaseDateTime":"2026%20dicembre%209","DetailsURL":"https%3A%2F%2Fwww.nvidia.com%2Fit-it%2Fdrivers%2Fdetails%2F289067%2F","IsCRD":"1","IsBeta":"0"}},
        {"downloadInfo":{"Name":"Driver%20GeForce%20Game%20Ready","Version":"621.40","ReleaseDateTime":"2026%20novembre%2024","DetailsURL":"https%3A%2F%2Fwww.nvidia.com%2Fit-it%2Fdrivers%2Fdetails%2F288876%2F","IsCRD":"0","IsBeta":"0"}},
        {"downloadInfo":{"Name":"Driver%20GeForce%20Game%20Ready","Version":"621.47","ReleaseDateTime":"2026%20dicembre%201","DetailsURL":"https%3A%2F%2Fwww.nvidia.com%2Fit-it%2Fdrivers%2Fdetails%2F289059%2F","IsCRD":"0","IsBeta":"0"}},
        {"downloadInfo":{"Name":"Prova","Version":"630.01","ReleaseDateTime":"2026%20dicembre%2020","DetailsURL":"","IsCRD":"0","IsBeta":"1"}}]}
        """;

    private const string DiAmd = """
        <div data-json="[{&#34;url&#34;:&#34;https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-rx/radeon-rx-7000-series/amd-radeon-rx-7900-xtx.html&#34;,&#34;title&#34;:&#34;AMD Radeon™ RX 7900 XTX&#34;,&#34;sortWeight&#34;:3640},
        {&#34;url&#34;:&#34;https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-rx/radeon-rx-6000-series/amd-radeon-rx-6600m.html&#34;,&#34;title&#34;:&#34;AMD Radeon™ RX 6600M&#34;,&#34;sortWeight&#34;:3000}]"></div>
        <a href="https://drivers.amd.com/drivers/installer/26.20/whql/amd-software-adrenalin-edition-26.12.1-minimalsetup-261214_web.exe">Download</a>
        """;

    private const string DellaScheda = """
        <button> Windows 11 - 64-Bit Edition </button>
        <h4>Auto-Detect and Install</h4> <strong>Revision Number</strong> <p></p> <strong>Release Date</strong> <p> 2026-12-16 </p>
        <h4>AMD Software: Adrenalin Edition</h4> <strong>Revision Number</strong> <p>Adrenalin 26.12.2 (Optional)</p> <strong>File Size</strong> <p>983 MB</p> <strong>Release Date</strong> <p> 2026-12-22 </p>
        <h4>AMD Software: Adrenalin Edition</h4> <strong>Revision Number</strong> <p>Adrenalin 26.12.1 WHQL (Recommended)</p> <strong>File Size</strong> <p>983 MB</p> <strong>Release Date</strong> <p> 2026-12-16 </p>
        <a href="/en/resources/support-articles/release-notes/RN-RAD-WIN-26-12-1.html">Release Notes</a>
        <button> Windows 10 - 64-Bit Edition </button>
        <h4>AMD Software: Adrenalin Edition</h4> <strong>Revision Number</strong> <p>Adrenalin 26.6.1 WHQL (Recommended)</p> <strong>File Size</strong> <p>900 MB</p> <strong>Release Date</strong> <p> 2026-06-10 </p>
        <button> Windows 7 - 64-Bit Edition </button>
        <h4>AMD Software: Adrenalin Edition</h4> <strong>Revision Number</strong> <p>Adrenalin 22.6.1 Recommended (WHQL)</p> <strong>Release Date</strong> <p> 2022-06-21 </p>
        """;

    private readonly string cartella = Directory.CreateTempSubdirectory("gc-driver").FullName;
    private readonly Windows windows = new();
    private readonly Pagine rete = new()
    {
        ["https://www.nvidia.com/Download/API/lookupValueSearch.aspx"] = Schede,
        ["https://gfwsl.geforce.com/"] = Usciti,
        ["https://www.nvidia.com/it-it/software/nvidia-app/"] = "<a href='https://it.download.nvidia.com/nvapp/client/11.0.9.603/x64/NVIDIA_app_v11.0.9.603_x64.exe'>",
        ["https://www.amd.com/en/support/download/drivers.html"] = DiAmd,
        ["https://www.amd.com/en/support/downloads/drivers.html/graphics/"] = DellaScheda,
    };

    public void Dispose()
    {
        rete.Dispose();
        Butta(cartella);
    }

    [Fact]
    public async Task Nvidia_dice_l_ultimo_game_ready_per_questa_scheda()
    {
        windows.Pc = Con("NVIDIA GeForce RTX 4090", "610.47");
        var driver = Nuovo();
        Assert.Equal(new StatoDriver("nvidia", "GeForce RTX 4090", "610.47"), driver.Stato);
        await driver.Controlla();
        Assert.Equal(new StatoDriver("nvidia", "GeForce RTX 4090", "610.47")
        {
            Ultimo = "621.47", Quando = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(), Vecchio = true, Sicuro = true, App = "11.0.9.603",
        }, driver.Stato);
        Assert.Equal("https://www.nvidia.com/it-it/drivers/details/289059/", driver.Pagina);
        Assert.Contains(rete.Chieste, c => c.Contains("psid=127&pfid=995&osID=135", StringComparison.Ordinal));

        // Aggiornato mentre il programma è aperto: se ne accorge senza richiedere niente
        var volte = 0;
        driver.Cambiato += () => volte++;
        await driver.Riguarda();
        windows.Pc = Con("NVIDIA GeForce RTX 4090", "621.47");
        await driver.Riguarda();
        Assert.Equal((1, false), (volte, driver.Stato!.Vecchio));

        // Riaperto dopo un minuto lo sa già, e i numeri della scheda non li cerca più
        rete.Chieste.Clear();
        var riaperto = Nuovo();
        await riaperto.Comincia();
        Assert.Empty(rete.Chieste);
        Assert.Equal("621.47", riaperto.Stato!.Ultimo);
        await riaperto.Controlla();
        Assert.DoesNotContain(rete.Chieste, c => c.Contains("lookupValueSearch", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Amd_legge_la_pagina_della_scheda_e_preferisce_quello_consigliato()
    {
        windows.Pc = Con("AMD Radeon RX 7900 XTX", "26.9.2");
        var driver = Nuovo();
        await driver.Controlla();
        Assert.Equal(new StatoDriver("amd", "Radeon RX 7900 XTX", "26.9.2")
        {
            Ultimo = "26.12.1", Quando = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(), Vecchio = true, Sicuro = true, Novita = true, App = "26.12.1",
        }, driver.Stato);
        Assert.Equal("https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-rx/radeon-rx-7000-series/amd-radeon-rx-7900-xtx.html", driver.Pagina);
        Assert.Equal("https://www.amd.com/en/resources/support-articles/release-notes/RN-RAD-WIN-26-12-1.html", driver.Novita);
        Assert.Equal("26.6.1", Driver.DallaScheda(DellaScheda, "Windows 10 Pro 22H2")!.Value.Versione);
    }

    [Fact]
    public async Task Di_una_scheda_che_amd_non_elenca_non_si_dice_che_e_vecchia()
    {
        windows.Pc = Con("AMD Radeon(TM) Graphics", "25.1.1");
        var driver = Nuovo();
        await driver.Controlla();
        Assert.Equal(("26.12.1", false, false), (driver.Stato!.Ultimo, driver.Stato.Sicuro, driver.Stato.Vecchio));
    }

    [Fact]
    public async Task Di_una_scheda_che_nvidia_non_elenca_si_dice_quello()
    {
        windows.Pc = Con("NVIDIA GeForce RTX 9999", "700.10");
        var driver = Nuovo();
        await driver.Controlla();
        Assert.Null(driver.Stato!.Ultimo);
        Assert.Equal("NVIDIA non ha questa scheda nel suo elenco.", driver.Stato.Guaio?.Italiano);
    }

    [Fact]
    public async Task Senza_rete_si_dice_che_non_si_sa_e_quello_che_si_sapeva_resta()
    {
        windows.Pc = Con("NVIDIA GeForce RTX 4090", "610.47");
        var driver = Nuovo();
        rete.Staccata = true;
        await driver.Controlla();
        Assert.Null(driver.Stato!.Ultimo);
        Assert.Equal("NVIDIA non risponde, quindi non so qual è l'ultimo.", driver.Stato.Guaio?.Italiano);
        // Tornando alla finestra si riprova, ma non a ogni clic
        rete.Staccata = false;
        await driver.Riguarda();
        Assert.Null(driver.Stato.Ultimo);
        await Nuovo(TimeSpan.Zero).Riguarda();
        Assert.Equal("621.47", Nuovo().Stato!.Ultimo);
        await driver.Controlla();
        rete.Staccata = true;
        await driver.Controlla();
        Assert.Equal(("621.47", null), (driver.Stato.Ultimo, driver.Stato.Guaio));
    }

    [Fact]
    public async Task Cambiata_la_scheda_si_ricomincia_da_capo()
    {
        windows.Pc = Con("NVIDIA GeForce RTX 4090", "610.47");
        var driver = Nuovo();
        await driver.Controlla();
        windows.Pc = Con("AMD Radeon(TM) RX 6600M", "26.12.1");
        Assert.Null(driver.Stato!.Ultimo);
        await driver.Comincia();
        Assert.Equal(("26.12.1", true, false), (driver.Stato.Ultimo, driver.Stato.Sicuro, driver.Stato.Vecchio));
        windows.Pc = Con("Intel(R) Arc(TM) A770 Graphics", "32.0.101.6078");
        Assert.Null(driver.Stato);
        await driver.Controlla();
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4090", "127/995")]
    [InlineData("NVIDIA GeForce RTX 4070 Laptop GPU", "129/1006")]
    [InlineData("NVIDIA GeForce GTX 1060 6GB", "101/817")]
    [InlineData("NVIDIA GeForce GTX 1650 with Max-Q Design", "112/897")]
    [InlineData("NVIDIA RTX A2000 12GB", "119/1057")]
    [InlineData("NVIDIA GeForce RTX 9999", null)]
    public void Trova_la_scheda_nell_elenco_di_nvidia(string scheda, string? numeri) => Assert.Equal(numeri, Driver.Numeri(Schede, scheda));

    [Theory]
    [InlineData("610.47", "621.47", true)]
    [InlineData("621.47", "621.47", false)]
    [InlineData("622.10", "621.47", false)]
    [InlineData("26.9.2", "26.12.1", true)]
    [InlineData("32.0.21025.1024", "26.12.1", false)]
    [InlineData("", "621.47", false)]
    [InlineData("610.47", null, false)]
    public void Confronta_solo_quello_che_si_puo_confrontare(string installato, string? ultimo, bool vecchio) => Assert.Equal(vecchio, Driver.PiuVecchio(installato, ultimo));

    private Driver Nuovo(TimeSpan? pazienza = null) =>
        new(new HttpClient(rete, disposeHandler: false), windows, new Diario(Path.Combine(cartella, "diario.txt")), cartella) { Pazienza = pazienza ?? TimeSpan.FromMinutes(5) };

    internal static Pc Con(string scheda, string driver) => new("", scheda, driver, 32, "Windows 11 Pro 25H2");
}

/// <summary>Una rete con poche pagine, trovate da come comincia l'indirizzo.</summary>
internal sealed class Pagine : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, string> pagine = [];

    public string this[string inizio] { set => pagine[inizio] = value; }
    public ConcurrentQueue<string> Chieste { get; } = [];
    public bool Staccata { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage domanda, CancellationToken stop)
    {
        if (Staccata)
        {
            throw new HttpRequestException("Rete staccata");
        }
        var indirizzo = domanda.RequestUri!.AbsoluteUri;
        Chieste.Enqueue(indirizzo);
        var trovata = pagine.Where(p => indirizzo.StartsWith(p.Key, StringComparison.Ordinal)).Select(p => p.Value).FirstOrDefault();
        return Task.FromResult(trovata is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(trovata) });
    }
}
