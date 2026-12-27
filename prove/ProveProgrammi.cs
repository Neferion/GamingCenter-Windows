using GamingCenter.Motore;

namespace GamingCenter.Prove;

/// <summary>I programmi su un Windows finto: cosa si vede di ognuno, e la fila dei lavori.</summary>
public sealed class ProveProgrammi : IDisposable
{
    private static readonly Catalogo Catalogo = Catalogo.Carica();

    private readonly string cartella = Directory.CreateTempSubdirectory("gc-programmi").FullName;
    private readonly Windows windows = new();
    private readonly Winget winget = new();
    private readonly Programmi programmi;

    public ProveProgrammi() => programmi = new Programmi(Catalogo, winget, windows, new Diario(Path.Combine(cartella, "diario.txt")));

    public void Dispose()
    {
        programmi.Dispose();
        Directory.Delete(cartella, true);
    }

    [Fact]
    public async Task Prima_di_winget_vale_il_menu_start()
    {
        windows.Menu.Add("OBS Studio");
        Assert.False(programmi.Controllato);
        await programmi.Controlla();
        Assert.True(programmi.Controllato);
        Assert.Equal(Presenza.Presente, Stato("obs").Presenza);
        Assert.True(Stato("obs").SiApre);
        Assert.Equal(Presenza.Assente, Stato("heroic").Presenza);
        Assert.Equal(Presenza.Pagina, Stato("luna").Presenza);
    }

    [Fact]
    public async Task Installato_anche_se_winget_non_sa_la_versione()
    {
        winget.Installati["OBSProject.OBSStudio"] = new Pacchetto(null, "33.0.3", false);
        await programmi.Controlla();
        Assert.Equal(Presenza.Presente, Stato("obs").Presenza);
        Assert.False(Stato("obs").SiApre);
    }

    [Fact]
    public async Task Chi_si_aggiorna_da_solo_non_da_falsi_allarmi()
    {
        winget.Installati["Discord.Discord"] = new Pacchetto("1.0.9000", "1.0.9275", true);
        winget.Installati["OBSProject.OBSStudio"] = new Pacchetto("32.0.0", "33.0.3", true);
        await programmi.Controlla();
        Assert.Equal(Presenza.Presente, Stato("discord").Presenza);
        Assert.Equal(Presenza.DaAggiornare, Stato("obs").Presenza);
        Assert.Equal(1, programmi.AggiornaTutti());
        await Finche(() => Stato("obs").Lavoro is { InCorso: false });
        Assert.Equal(["aggiorna OBSProject.OBSStudio"], winget.Fatti);
        Assert.Equal(Presenza.Presente, Stato("obs").Presenza);
    }

    [Fact]
    public async Task Installa_e_aspetta_la_voce_nel_menu_start()
    {
        programmi.Metti("moonlight", Cosa.Installa);
        await Finche(() => Stato("moonlight").Lavoro is { Fase: Fase.Finito } && Stato("moonlight").Presenza == Presenza.Presente);
        Assert.False(Stato("moonlight").SiApre);
        windows.Menu.Add("Moonlight");
        await Finche(() => Stato("moonlight").SiApre);
    }

    [Fact]
    public async Task Tolto_anche_se_la_voce_nel_menu_start_se_ne_va_dopo()
    {
        windows.Menu.Add("Moonlight");
        winget.Installati["MoonlightGameStreamingProject.Moonlight"] = new Pacchetto("6.2.0", "6.2.0", false);
        await programmi.Controlla();
        programmi.Metti("moonlight", Cosa.Togli);
        await Finche(() => Stato("moonlight").Lavoro is { Fase: Fase.Finito });
        windows.Menu.Clear();
        await Finche(() => Stato("moonlight").Presenza == Presenza.Assente);
    }

    [Fact]
    public async Task Tornando_alla_finestra_si_vede_cosa_e_cambiato_fuori()
    {
        await programmi.Controlla();
        var volte = 0;
        programmi.Cambiati += () => volte++;
        await programmi.Riguarda();
        Assert.Equal(0, volte);
        windows.Menu.Add("NVIDIA App");
        await programmi.Riguarda();
        Assert.Equal((1, Presenza.Presente), (volte, Stato("nvidia").Presenza));
    }

    [Fact]
    public async Task Chi_si_disinstalla_per_conto_suo_risulta_tolto_solo_quando_e_vero()
    {
        winget.Installati["Valve.Steam"] = new Pacchetto("2.10", "2.10", false);
        winget.Lento = true;
        await programmi.Controlla();
        Assert.True(Stato("steam").SiToglie);
        programmi.Metti("steam", Cosa.Togli);
        await Finche(() => winget.Fatti.Count == 1);
        await Task.Delay(300);
        Assert.True(Stato("steam").Lavoro is { InCorso: true });
        winget.Installati.Remove("Valve.Steam");
        await Finche(() => Stato("steam").Lavoro is { Fase: Fase.Finito, Messaggio: null });
        Assert.Equal(Presenza.Assente, Stato("steam").Presenza);
    }

    [Fact]
    public async Task Chi_apre_una_finestra_sua_resta_in_sospeso_finche_non_finisce()
    {
        using var svelti = new Programmi(Catalogo, winget, windows, new Diario(Path.Combine(cartella, "diario.txt"))) { Pazienza = TimeSpan.Zero };
        StatoProgramma Steam() => svelti.Elenco().First(s => s.Id == "steam");
        winget.Installati["Valve.Steam"] = new Pacchetto("2.10", "2.10", false);
        winget.Lento = true;
        svelti.Metti("steam", Cosa.Togli);
        await Finche(() => Steam().Lavoro is { Fase: Fase.Finito, InSospeso: true, Messaggio: not null });
        Assert.Equal(Presenza.Presente, Steam().Presenza);
        winget.Installati.Remove("Valve.Steam");
        await Finche(() => Steam() is { Presenza: Presenza.Assente, Lavoro: { InSospeso: false, Messaggio: null } });
    }

    [Fact]
    public async Task Uno_alla_volta_e_chi_e_in_fila_si_puo_annullare()
    {
        winget.Freno = new TaskCompletionSource();
        programmi.Metti("obs", Cosa.Installa);
        programmi.Metti("heroic", Cosa.Installa);
        await Finche(() => Stato("obs").Lavoro is { Fase: Fase.Scarico });
        Assert.Equal(Fase.Attesa, Stato("heroic").Lavoro!.Fase);
        programmi.Annulla("heroic");
        winget.Freno.SetResult();
        await Finche(() => Stato("heroic").Lavoro is { InCorso: false });
        Assert.Equal(Fase.Annullato, Stato("heroic").Lavoro!.Fase);
        Assert.Equal(["installa OBSProject.OBSStudio"], winget.Fatti);
    }

    [Fact]
    public async Task Se_va_male_si_dice_perche_e_si_puo_nascondere()
    {
        winget.Guasto = "Il download non è riuscito.";
        programmi.Metti("obs", Cosa.Installa);
        await Finche(() => Stato("obs").Lavoro is { InCorso: false });
        Assert.Equal((Fase.Fallito, "Il download non è riuscito."), (Stato("obs").Lavoro!.Fase, Stato("obs").Lavoro!.Messaggio));
        programmi.Scorda("obs");
        Assert.Null(Stato("obs").Lavoro);
    }

    [Fact]
    public async Task Senza_winget_si_vede_il_guaio_e_il_resto_funziona()
    {
        winget.Muto = "Su questo PC manca winget.";
        windows.Menu.Add("Steam");
        await programmi.Controlla();
        Assert.Equal("Su questo PC manca winget.", programmi.Guaio);
        Assert.Equal(Presenza.Presente, Stato("steam").Presenza);
        winget.Muto = null;
        await programmi.Controlla();
        Assert.Null(programmi.Guaio);
    }

    [Fact]
    public void Chi_sta_solo_sul_suo_sito_non_si_installa() =>
        Assert.Throws<Problema>(() => programmi.Metti("nvidia", Cosa.Installa));

    private StatoProgramma Stato(string id) => programmi.Elenco().First(s => s.Id == id);

    private static async Task Finche(Func<bool> vero)
    {
        for (var giro = 0; giro < 200; giro++)
        {
            if (vero())
            {
                return;
            }
            await Task.Delay(50);
        }
        Assert.Fail("Ho aspettato dieci secondi per niente.");
    }

    private sealed class Windows : ISistema
    {
        public List<string> Menu { get; } = [];
        public string? CartellaSteam => null;
        public uint AccountSteam => 0;
        public int GiocoAcceso => 0;
        public Pc Pc => new("", "", "", 0, "");
        public IReadOnlyList<VoceMenu> MenuStart() => [.. Menu.Select(n => new VoceMenu(n, n))];
        public void Avvia(VoceMenu voce) { }
        public byte[]? Icona(VoceMenu voce) => null;
        public string? Comando(string nome, string pacchetto) => null;
        public string? File(string percorso) => null;
        public void AvviaFile(string percorso) { }
        public void Apri(string indirizzo) { }
        public void ApriCartella(string cartella) { }
        public byte[] Cifra(byte[] dati) => dati;
        public byte[] Decifra(byte[] dati) => dati;
    }

    private sealed class Winget : IWinget
    {
        public Dictionary<string, Pacchetto> Installati { get; } = [];
        public List<string> Fatti { get; } = [];
        public TaskCompletionSource? Freno { get; set; }
        public string? Guasto { get; set; }
        public string? Muto { get; set; }

        /// <summary>Il programma di disinstallazione torna subito, e finisce dopo.</summary>
        public bool Lento { get; set; }

        public Task<IReadOnlyDictionary<string, Pacchetto>> Stato(IReadOnlyCollection<string> numeri, CancellationToken stop) =>
            Muto is null ? Task.FromResult<IReadOnlyDictionary<string, Pacchetto>>(new Dictionary<string, Pacchetto>(Installati)) : throw new Problema(Muto);

        public async Task<bool> Metti(string numero, bool aggiorna, string? cartella, IProgress<Passo> passi, CancellationToken stop)
        {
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
}
