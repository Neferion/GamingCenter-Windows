using GamingCenter.Motore;

namespace GamingCenter.Prove;

/// <summary>Cosa si dice a chi ha la finestra nascosta, e quando invece si sta zitti.</summary>
public sealed class ProveAvvisi : IDisposable
{
    private static readonly Catalogo Catalogo = Catalogo.Carica();

    private readonly string cartella = Directory.CreateTempSubdirectory("gc-avvisi").FullName;
    private readonly Windows windows = new();
    private readonly Winget winget = new();
    private readonly Pagine rete = new();
    private readonly Programmi programmi;
    private readonly Driver driver;
    private readonly Proprio proprio;
    private readonly Avvisi avvisi;
    private readonly List<Avviso> arrivati = [];
    private bool voluti = true;

    public ProveAvvisi()
    {
        programmi = new Programmi(Catalogo, winget, windows, new Diario(Path.Combine(cartella, "diario.txt"))) { Pazienza = TimeSpan.Zero };
        driver = new Driver(new HttpClient(rete, disposeHandler: false), windows, new Diario(Path.Combine(cartella, "diario.txt")), cartella);
        proprio = new Proprio(new HttpClient(rete, disposeHandler: false), new Diario(Path.Combine(cartella, "diario.txt")), "1.0");
        avvisi = new Avvisi(programmi, Catalogo, driver, proprio, windows) { Voluti = () => voluti, Ogni = TimeSpan.Zero, Passo = TimeSpan.FromMilliseconds(40) };
        avvisi.Arriva += a => { lock (arrivati) { arrivati.Add(a); } };
    }

    public void Dispose()
    {
        avvisi.Dispose();
        programmi.Dispose();
        rete.Dispose();
        Butta(cartella);
    }

    [Fact]
    public async Task Dice_com_e_andata_solo_se_la_finestra_e_nascosta()
    {
        programmi.Metti("obs", Cosa.Installa);
        await Finche(() => Finito("obs"));
        await Task.Delay(100);
        Assert.Empty(arrivati);

        avvisi.Nascosta = true;
        programmi.Metti("moonlight", Cosa.Installa);
        await Finche(() => arrivati.Count > 0);
        Assert.Equal(new Avviso("Moonlight è installato", "È pronto da aprire.", "cloud"), Assert.Single(arrivati));
    }

    [Fact]
    public async Task Tanti_lavori_in_fila_sono_un_avviso_solo()
    {
        avvisi.Nascosta = true;
        winget.Freno = new TaskCompletionSource();
        foreach (var id in new[] { "obs", "moonlight", "heroic" })
        {
            programmi.Metti(id, Cosa.Installa);
        }
        winget.Freno.SetResult();
        await Finche(() => arrivati.Count > 0);
        await Task.Delay(100);
        Assert.Equal("Ho finito: 3 programmi a posto", Assert.Single(arrivati).Titolo);
        Assert.Contains("Moonlight", arrivati[0].Testo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Se_va_male_dice_perche()
    {
        avvisi.Nascosta = true;
        winget.Guasto = "Manca lo spazio sul disco.";
        programmi.Metti("obs", Cosa.Installa);
        await Finche(() => arrivati.Count > 0);
        Assert.Equal(("OBS Studio non si è installato", "Manca lo spazio sul disco."), (arrivati[0].Titolo, arrivati[0].Testo));
    }

    [Fact]
    public async Task Delle_versioni_nuove_parla_una_volta_sola()
    {
        winget.Installati["OBSProject.OBSStudio"] = new Pacchetto("32.0.0", "33.0.3", true);
        await programmi.Controlla();
        // Questo lo ha visto nella finestra, prima di nasconderla
        avvisi.Nascosta = true;
        avvisi.Comincia();
        await Task.Delay(300);
        Assert.Empty(arrivati);

        winget.Installati["MoonlightGameStreamingProject.Moonlight"] = new Pacchetto("6.1.0", "6.2.0", true);
        await Finche(() => arrivati.Count > 0);
        await Task.Delay(300);
        Assert.Equal(new Avviso("C'è una versione nuova di Moonlight", "Si aggiorna da qui con un clic.", "aggiornamenti"), Assert.Single(arrivati));
    }

    [Fact]
    public async Task Del_driver_dice_quale_e_uscito()
    {
        rete["https://www.amd.com/en/support/download/drivers.html"] = """{"url":"https://www.amd.com/en/graphics/7900","title":"AMD Radeon™ RX 7900 XTX"}""";
        rete["https://www.amd.com/en/graphics/7900"] = "<strong>Revision Number</strong> <p>Adrenalin 26.12.1 WHQL (Recommended)</p> <strong>Release Date</strong> <p>2026-12-16</p>";
        windows.Pc = ProveDriver.Con("AMD Radeon RX 7900 XTX", "26.9.2");
        avvisi.Nascosta = true;
        avvisi.Comincia();
        await Finche(() => arrivati.Count > 0);
        await Task.Delay(200);
        Assert.Equal(new Avviso("È uscito il driver 26.12.1", "La tua Radeon RX 7900 XTX ha ancora il 26.9.2.", "aggiornamenti"), Assert.Single(arrivati));
    }

    [Theory]
    [InlineData("v1.1", "1.1")]
    [InlineData("v1.10.2", "1.10.2")]
    [InlineData("v1.0", null)]
    [InlineData("v0.9", null)]
    [InlineData("prova", null)]
    public async Task Sa_se_e_uscita_una_versione_nuova_di_se_stesso(string ultima, string? nuova)
    {
        rete[Proprio.Domanda] = $$"""{"tag_name":"{{ultima}}"}""";
        await proprio.Controlla();
        Assert.Equal(nuova, proprio.Nuova);
    }

    [Fact]
    public async Task Avvisa_una_volta_sola_della_sua_versione_nuova_e_senza_github_sta_zitto()
    {
        avvisi.Nascosta = true;
        avvisi.Comincia();
        await Finche(() => programmi.Controllato);
        await Task.Delay(150);
        Assert.Empty(arrivati);
        rete[Proprio.Domanda] = """{"tag_name":"v1.1"}""";
        await Finche(() => arrivati.Count > 0);
        await Task.Delay(200);
        Assert.Equal(new Avviso("È uscito il Gaming Center 1.1", "Si scarica dalla pagina degli aggiornamenti.", "aggiornamenti"), Assert.Single(arrivati));
    }

    [Fact]
    public async Task Mentre_si_gioca_o_se_non_li_si_vuole_non_disturba_nessuno()
    {
        avvisi.Nascosta = true;
        windows.GiocoAcceso = 730;
        avvisi.Comincia();
        winget.Installati["OBSProject.OBSStudio"] = new Pacchetto("32.0.0", "33.0.3", true);
        await Task.Delay(300);
        Assert.False(programmi.Controllato);

        voluti = false;
        windows.GiocoAcceso = 0;
        await Task.Delay(300);
        Assert.False(programmi.Controllato);

        voluti = true;
        await Finche(() => arrivati.Count > 0);
    }

    [Theory]
    [InlineData(2, 0, "Ho finito: 2 programmi a posto", "A posto: B0 e B1.")]
    [InlineData(1, 1, "Ho finito, ma non tutto è andato bene", "A posto: B0. Da riprovare: M0.")]
    [InlineData(0, 2, "Qualcosa è andato storto con 2 programmi", "Da riprovare: M0 e M1.")]
    [InlineData(7, 0, "Ho finito: 7 programmi a posto", "A posto: B0, B1, B2, B3 e altri 3.")]
    public void Il_riassunto_dice_la_verita(int bene, int male, string titolo, string testo)
    {
        var avviso = Avvisi.Racconta([.. Tanti(bene, "B", Fase.Finito), .. Tanti(male, "M", Fase.Fallito)], _ => "");
        Assert.Equal((titolo, testo), (avviso.Titolo, avviso.Testo));
    }

    [Fact]
    public void Chi_aspetta_una_risposta_non_e_ancora_installato() =>
        Assert.Equal(new Avviso("Battle.net aspetta una tua risposta", "Rispondi.", "negozi"),
            Avvisi.Racconta([new Lavoro("battlenet", "Battle.net", Cosa.Installa, Fase.Finito) { InSospeso = true, Messaggio = Detto.Nome("Rispondi.") }], _ => "negozi"));

    private bool Finito(string id) => programmi.Lavori().FirstOrDefault(l => l.Id == id) is { InCorso: false };

    private static IEnumerable<Lavoro> Tanti(int quanti, string nome, Fase fase) =>
        Enumerable.Range(0, quanti).Select(i => new Lavoro($"{nome}{i}", $"{nome}{i}", Cosa.Aggiorna, fase));
}
