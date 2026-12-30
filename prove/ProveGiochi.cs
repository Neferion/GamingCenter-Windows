using System.Net;
using GamingCenter.Motore;

namespace GamingCenter.Prove;

/// <summary>La raccolta: quello che c'è sul disco insieme a quello che dice il negozio, anche quando la rete va e viene.</summary>
public sealed class ProveGiochi : IDisposable
{
    private readonly SteamFinto steam = new();
    private readonly string cartella = Directory.CreateTempSubdirectory("gc-giochi").FullName;
    private readonly Rete rete = new();
    private readonly HttpClient cliente;
    private readonly Windows windows;
    private readonly Giochi giochi;

    public ProveGiochi()
    {
        cliente = new HttpClient(rete);
        windows = new Windows(steam.Radice);
        giochi = new Giochi(windows, new Negozio(cliente, cartella), new Diario(Path.Combine(cartella, "diario.txt"))) { Attesa = TimeSpan.Zero };
    }

    public void Dispose()
    {
        giochi.Dispose();
        cliente.Dispose();
        steam.Dispose();
        Butta(cartella);
    }

    [Fact]
    public async Task Senza_rete_si_vedono_i_giochi_e_quando_torna_arrivano_le_copertine()
    {
        rete.Staccata = true;
        giochi.Sorveglia();
        await Finche(() => giochi.Elenco().Completa);
        var prima = giochi.Elenco();
        Assert.Equal(["Counter-Strike 2", "Cyberpunk 2077", "Dota 2"], prima.Giochi.Select(g => g.Nome).Order());
        Assert.DoesNotContain(prima.Giochi, g => g.Copertina.Any(c => c.StartsWith("https://", StringComparison.Ordinal)));

        rete.Staccata = false;
        await Finche(() => giochi.Elenco().Giochi.First(g => g.Id == 730).Copertina.Length > 0);
        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/730/copertina.jpg", giochi.Elenco().Giochi.First(g => g.Id == 730).Copertina[0]);
        // Quello mai installato si riconosce solo adesso che il negozio dice cos'è
        Assert.Contains(giochi.Elenco().Giochi, g => g is { Id: 620, Stato: StatoGioco.Assente });
        // Nel diario il guaio c'è una volta sola, non a ogni tentativo
        Assert.Single(File.ReadAllLines(Path.Combine(cartella, "diario.txt")), r => r.Contains("Non riesco a raggiungere Steam", StringComparison.Ordinal));
    }

    [Fact]
    public void Chi_presta_solo_dei_file_non_c_e_e_il_diario_dice_perche()
    {
        Assert.DoesNotContain(giochi.Elenco().Giochi, g => g.Id == 1416260);
        giochi.Elenco();
        var diario = File.ReadAllLines(Path.Combine(cartella, "diario.txt"));
        Assert.Single(diario, r => r.Contains("1416260 SpellForce 3 Versus Edition: presta solo dei file a un altro gioco, StateFlags 70", StringComparison.Ordinal));
        Assert.Single(diario, r => r.EndsWith("1493710 Proton Experimental: serve solo a Linux", StringComparison.Ordinal));
        Assert.Single(diario, r => r.Contains("1091500 Cyberpunk 2077: da aggiornare, StateFlags 6, buildid 16, TargetBuildID 17", StringComparison.Ordinal));
    }

    /// <summary>Apre Steam, comincia un download, Steam si chiude: la finestra lo sa ogni volta, senza che nessuno tocchi le schede sul disco.</summary>
    [Fact]
    public void Segue_steam_mentre_lavora()
    {
        var avvisi = 0;
        giochi.Cambiati += () => avvisi++;
        StatoGioco Dota() => giochi.Elenco().Giochi.Single(g => g.Id == 570).Stato;
        Assert.False(giochi.Elenco().SteamAperto);
        Assert.Equal(StatoGioco.InCoda, Dota());

        windows.SteamAperto = true;
        steam.Scrivi("logs/content_log.txt", "[2026-12-30 18:16:00] Client version: 1797911874\n[2026-12-30 18:16:01] AppID 570 state changed : Update Required,Update Queued,Update Running,Update Started,\n");
        giochi.Riguarda();
        Assert.Equal((1, true, StatoGioco.InArrivo), (avvisi, giochi.Elenco().SteamAperto, Dota()));

        giochi.Riguarda();
        Assert.Equal(1, avvisi);
        giochi.Riguarda(tutto: true);
        Assert.Equal(2, avvisi);

        // Un aggiornamento che Steam rimanda arriva alla finestra con la sua ora, e non come se fosse in coda
        (Turno, long) Cyberpunk() => giochi.Elenco().Giochi.Where(g => g.Id == 1091500).Select(g => (g.Turno, g.Quando)).Single();
        Assert.Equal((Turno.Fuori, 0), Cyberpunk());
        File.AppendAllText(Path.Combine(steam.Radice, "logs", "content_log.txt"), "[2026-12-30 18:16:05] AppID 1091500 state changed : Update Required,Fully Installed, (Update delayed for 3600 secs)\n");
        giochi.Riguarda();
        Assert.Equal((3, (Turno.Programmato, new DateTimeOffset(new DateTime(2026, 12, 30, 19, 16, 5, DateTimeKind.Local)).ToUnixTimeSeconds())), (avvisi, Cyberpunk()));

        windows.SteamAperto = false;
        giochi.Riguarda();
        Assert.Equal((4, false, StatoGioco.InCoda), (avvisi, giochi.Elenco().SteamAperto, Dota()));
        Assert.Equal((Turno.Nessuno, 0), Cyberpunk());
    }

    [Fact]
    public async Task La_copertina_scelta_dalla_persona_vince_su_quella_del_negozio()
    {
        giochi.Sorveglia();
        await Finche(() => giochi.Elenco().Giochi.First(g => g.Id == 1091500).Copertina.Length > 1);
        Assert.Equal("/steam/1091500/copertina", giochi.Elenco().Giochi.First(g => g.Id == 1091500).Copertina[0]);
    }

    private sealed class Rete : HttpMessageHandler
    {
        public bool Staccata { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Staccata)
            {
                throw new HttpRequestException("La rete non c'è.");
            }
            var schede = new[] { 730, 1091500, 570, 620 }.Select(n =>
                $$$"""{"id":{{{n}}},"appid":{{{n}}},"success":1,"type":0,"name":"Gioco {{{n}}}","assets":{"asset_url_format":"steam/apps/{{{n}}}/${FILENAME}","library_capsule":"copertina.jpg"}}""");
            var testo = request.RequestUri!.AbsolutePath.Contains("GetItems", StringComparison.Ordinal)
                ? $$$"""{"response":{"store_items":[{{{string.Join(',', schede)}}}]}}"""
                : """{"response":{"tags":[]}}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(testo) });
        }
    }
}
