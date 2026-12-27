using System.Net;
using GamingCenter.Motore;

namespace GamingCenter.Prove;

/// <summary>Gli screenshot sparsi per il disco, come li lasciano i programmi veri, e gli album che ne escono.</summary>
public sealed class ProveCatture : IDisposable
{
    private static readonly DateTime Inizio = new(2026, 12, 1, 20, 0, 0, DateTimeKind.Utc);

    private readonly SteamFinto steam = new();
    private readonly string casa = Directory.CreateTempSubdirectory("gc-catture").FullName;
    private readonly HttpClient rete = new(new Muta());
    private readonly Windows windows;
    private readonly Giochi giochi;
    private readonly Catture catture;
    private int quanti;

    public ProveCatture()
    {
        windows = new Windows(steam.Radice)
        {
            Cartelle = new Cartelle(In("Documenti"), In("Immagini"), In("Video"), In("Salvataggi"), In("Video/Captures"), In("Altrove")),
        };
        var negozio = new Negozio(rete, In("negozio"));
        giochi = new Giochi(windows, negozio, new Diario(In("diario.txt")));
        catture = new Catture(giochi, negozio, windows);
    }

    public void Dispose()
    {
        giochi.Dispose();
        rete.Dispose();
        steam.Dispose();
        Directory.Delete(casa, true);
    }

    [Fact]
    public async Task Ogni_programma_ha_il_suo_posto_e_ogni_gioco_il_suo_album()
    {
        Scatta(DaSteam(730, "20261201200000_1.jpg"));
        Scatta(DaSteam(730, "thumbnails/20261201200000_1.jpg"));
        Scatta(In("Video/NVIDIA/Cyberpunk 2077/Cyberpunk 2077 Screenshot 2026.12.01 - 21.00.00.00.png"));
        Scatta(In("Altrove/Counter-strike 2/Counter-strike 2 Screenshot 2026.12.01 - 21.00.00.00.png"));
        Scatta(In("Video/Radeon ReLive/Dota 2/Dota 2_2026.12.01-21.00.png"));
        Scatta(In("Video/Captures/Cyberpunk 2077 (C) 2020 by CD Projekt RED 2026-12-01 21-00-00.png"));
        Scatta(In("Immagini/Cyberpunk 2077/photomode_01122026_210000.png"));
        Scatta(In("Documenti/My Games/Dota 2/Screenshots/foto.png"));
        Scatta(Path.Combine(steam.Radice, "steamapps/common/Counter-Strike 2/screenshots/de_dust2.jpg"));

        var album = await catture.Leggi([]);
        Assert.Equal(["Counter-Strike 2", "Dota 2", "Cyberpunk 2077"], album.Select(a => a.Nome));
        Assert.Equal(["Cartella del gioco", "NVIDIA", "Steam"], album.First(a => a.Gioco == 730).Catture.Select(c => c.Da));
        Assert.Equal(["Documenti", "AMD"], album.First(a => a.Gioco == 570).Catture.Select(c => c.Da));
        Assert.Equal(["Immagini", "Xbox Game Bar", "NVIDIA"], album.First(a => a.Gioco == 1091500).Catture.Select(c => c.Da));
    }

    [Fact]
    public async Task Le_foto_di_casa_restano_fuori()
    {
        Scatta(In("Immagini/Vacanze/mare.jpg"));
        Scatta(In("Immagini/Dota 2.png"));
        Scatta(In("Video/Compleanno/torta.png"));
        Scatta(In("Documenti/Dota 2/appunti/schema.png"));
        Assert.Empty(await catture.Leggi([]));
    }

    [Fact]
    public async Task Chi_non_e_in_libreria_ha_il_suo_album_e_chi_non_si_riconosce_sta_a_parte()
    {
        Scatta(In("Video/NVIDIA/Fortnite/Fortnite Screenshot 2026.12.01 - 21.00.00.00.png"));
        Scatta(In("Video/Captures/Palworld 2026-12-01 21-00-00.png"));
        Scatta(DaSteam("3405691582", "20261201200000_1.jpg"));
        Scatta(DaSteam(620, "20261201200000_1.jpg"));
        Scatta(DaSteam(888, "20261201200000_1.jpg"));
        var album = await catture.Leggi([]);
        // Il nome del 620 lo sa il negozio, quello dell'888 nessuno
        Assert.Equal(["Gioco 888", "Portal 2", "Altri screenshot", "Fortnite"], album.Select(a => a.Nome));
        Assert.Equal(2, album.First(a => a.Nome == Catture.SenzaGioco).Catture.Count);
        Assert.Equal(["888", "620"], album.Take(2).Select(a => a.Chiave));
        Assert.All(album.Skip(2), a => Assert.StartsWith("x", a.Chiave, StringComparison.Ordinal));
    }

    [Fact]
    public async Task La_copia_a_piena_qualita_di_steam_prende_il_posto_dell_altra()
    {
        var copia = In("Copie di Steam");
        steam.Scrivi("userdata/4/config/localconfig.vdf", $$"""
            "UserLocalConfigStore" { "system" { "InGameOverlayScreenshotSaveUncompressed" "1" "InGameOverlayScreenshotSaveUncompressedPath" "{{copia.Replace("\\", "\\\\", StringComparison.Ordinal)}}" } }
            """);
        Scatta(DaSteam(730, "20261201200000_1.jpg"));
        Scatta(DaSteam(730, "20261130200000_1.jpg"));
        Scatta(Path.Combine(copia, "730_20261201200000_1.png"));
        Scatta(Path.Combine(copia, "gatto.png"));
        var album = Assert.Single(await catture.Leggi([]));
        Assert.Equal(["730_20261201200000_1.png", "20261130200000_1.jpg"], album.Catture.Select(c => Path.GetFileName(c.File)));
        Assert.All(album.Catture, c => Assert.Equal("Steam", c.Da));
    }

    [Fact]
    public async Task Di_uno_screenshot_in_hdr_salvato_due_volte_se_ne_vede_uno()
    {
        Scatta(In("Video/NVIDIA/Cyberpunk 2077/uno.jxr"));
        Scatta(In("Video/NVIDIA/Cyberpunk 2077/uno.png"));
        Scatta(In("Video/NVIDIA/Cyberpunk 2077/due.jxr"));
        var album = Assert.Single(await catture.Leggi([]));
        Assert.Equal(["due.jxr", "uno.png"], album.Catture.Select(c => Path.GetFileName(c.File)));
    }

    [Fact]
    public async Task Le_cartelle_aggiunte_valgono_come_le_altre()
    {
        Scatta(In("Disco D/Cyberpunk 2077/notte.png"));
        Scatta(In("Disco D/Dota 2 Screenshot 2026.12.01 - 21.00.00.00.png"));
        Assert.Empty(await catture.Leggi([]));
        var album = await catture.Leggi([In("Disco D") + Path.DirectorySeparatorChar, In("Non c'è")]);
        Assert.Equal(["Dota 2", "Cyberpunk 2077"], album.Select(a => a.Nome));
        Assert.All(album, a => Assert.Equal("Disco D", a.Catture[0].Da));
    }

    [Fact]
    public async Task Alla_pagina_arrivano_solo_file_gia_elencati()
    {
        Scatta(In("Video/NVIDIA/Cyberpunk 2077/uno.png"));
        Scatta(In("Video/NVIDIA/Cyberpunk 2077/due.jxr"));
        var album = Assert.Single(await catture.Leggi([]));
        using var programmi = new Programmi(Catalogo.Carica(), new Winget(), windows, new Diario(In("diario.txt")));
        var figure = new Figure(giochi, programmi, catture, Catalogo.Carica(), windows, rete, In("dati"));
        foreach (var cattura in album.Catture)
        {
            // Quello in HDR arriva tradotto; dell'altro, se Windows non fa la miniatura, arriva l'originale
            var tipo = cattura.File.EndsWith(".jxr", StringComparison.Ordinal) ? "image/jpeg" : "image/png";
            Assert.Equal(tipo, (await figure.Trova($"cattura/{cattura.Chiave}/grande"))?.Tipo);
        }
        Assert.NotNull(await figure.Trova($"cattura/{album.Catture[1].Chiave}/piccola"));
        Assert.Null(await figure.Trova("cattura/../../diario.txt/grande"));
        Assert.Null(await figure.Trova($"cattura/{new string('0', 24)}/grande"));
        Assert.Null(await figure.Trova($"cattura/{album.Catture[0].Chiave}/altro"));
    }

    private string In(string dove) => Path.Combine(casa, dove);

    private string DaSteam(object gioco, string file) => Path.Combine(steam.Radice, $"userdata/4/760/remote/{gioco}/screenshots/{file}");

    /// <summary>Un file che comincia come un PNG vero. Ognuno è di un'ora dopo l'altro.</summary>
    private void Scatta(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, [0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
        File.SetLastWriteTimeUtc(file, Inizio.AddHours(quanti++));
    }

    private sealed class Muta : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(request.RequestUri!.AbsolutePath.Contains("GetItems", StringComparison.Ordinal)
                    ? """{"response":{"store_items":[{"id":620,"appid":620,"success":1,"type":0,"name":"Portal 2"}]}}"""
                    : """{"response":{"tags":[]}}"""),
            });
    }
}
