using GamingCenter.Motore;

namespace GamingCenter.Prove;

/// <summary>Una cartella di Steam finta ma fatta come quella vera, con due dischi e due account.</summary>
public sealed class SteamFinto : IDisposable
{
    public SteamFinto()
    {
        Radice = Directory.CreateTempSubdirectory("gc-steam-").FullName;
        Altro = Directory.CreateTempSubdirectory("gc-disco-").FullName;
        Directory.CreateDirectory(Path.Combine(Altro, "steamapps"));
        Scrivi("steamapps/libraryfolders.vdf", $$"""
            "libraryfolders"
            {
                "0" { "path" "{{Doppie(Radice)}}" "apps" { "730" "1" } }
                "1" { "path" "{{Doppie(Altro)}}" }
                "2" { "path" "{{Doppie(Path.Combine(Radice, "staccato"))}}" }
            }
            """);
        Scrivi("config/loginusers.vdf", """
            "users"
            {
                "76561197960265729" { "PersonaName" "Prima" "MostRecent" "0" "Timestamp" "200" }
                "76561197960265732" { "PersonaName" "Neferion" "MostRecent" "1" "Timestamp" "100" }
            }
            """);
        Scrivi("userdata/4/config/localconfig.vdf", """
            "UserLocalConfigStore" { "Software" { "Valve" { "Steam" { "apps" {
                "730" { "LastPlayed" "1798000000" "Playtime" "2520" "Playtime2wks" "90" }
                "39210" { "LastPlayed" "1700000000" "Playtime" "60" }
                "440" { "cloud" { "last_sync_state" "synchronized" } }
            } } } } }
            """);
        Gioco(Radice, 730, "Counter-Strike 2", 4, "\"SizeOnDisk\" \"35000000000\"");
        Gioco(Altro, 1091500, "Cyberpunk 2077", 6, "\"buildid\" \"16\" \"TargetBuildID\" \"17\"");
        Gioco(Altro, 570, "Dota 2", 1026, "\"BytesToDownload\" \"1000\" \"BytesDownloaded\" \"250\"");
        Gioco(Radice, 228980, "Steamworks Common Redistributables", 4);
        Gioco(Radice, 1416260, "SpellForce 3 Versus Edition", 70, "\"LastOwner\" \"0\" \"buildid\" \"16\" \"TargetBuildID\" \"17\"");
        File.WriteAllText(Path.Combine(Altro, "steamapps", "appmanifest_999.acf"), "\"AppState\" { \"appid\" \"999\"");
        Scrivi("appcache/librarycache/1091500/abc123/library_600x900.jpg", "x");
        Scrivi("appcache/librarycache/1091500/abc123/logo.png", "x");
        Scrivi("appcache/librarycache/620_library_hero.jpg", "x");
        Scrivi("userdata/4/config/grid/1091500p.png", "mia");
    }

    public string Radice { get; }

    public string Altro { get; }

    public void Scrivi(string file, string testo)
    {
        var dove = Path.Combine(Radice, file);
        Directory.CreateDirectory(Path.GetDirectoryName(dove)!);
        File.WriteAllText(dove, testo);
    }

    public static void Gioco(string libreria, int id, string nome, int stato, string altro = "") =>
        File.WriteAllText(Path.Combine(libreria, "steamapps", $"appmanifest_{id}.acf"),
            $"\"AppState\"\n{{\n\t\"appid\"\t\t\"{id}\"\n\t\"name\"\t\t\"{nome}\"\n\t\"StateFlags\"\t\t\"{stato}\"\n\t\"installdir\"\t\t\"{nome}\"\n{altro}\n}}\n");

    public void Dispose()
    {
        Directory.Delete(Radice, true);
        Directory.Delete(Altro, true);
    }

    private static string Doppie(string percorso) => percorso.Replace("\\", "\\\\", StringComparison.Ordinal);
}

public class ProveSteam
{
    [Fact]
    public void Trova_i_giochi_su_tutti_i_dischi()
    {
        using var finto = new SteamFinto();
        var steam = new Steam(finto.Radice);
        Assert.Equal(2, steam.Librerie().Count);
        var giochi = steam.Installati().ToDictionary(g => g.Id);
        Assert.Equal([570, 730, 1091500], giochi.Keys.Order());
        Assert.Equal(StatoGioco.Pronto, giochi[730].Stato);
        Assert.Equal(35000000000, giochi[730].Spazio);
        Assert.Equal(StatoGioco.DaAggiornare, giochi[1091500].Stato);
        Assert.Equal(StatoGioco.InArrivo, giochi[570].Stato);
        Assert.Equal(0.25, giochi[570].Avanzamento);
        Assert.Equal(Path.Combine(finto.Altro, "steamapps", "common", "Cyberpunk 2077"), giochi[1091500].Cartella);
    }

    [Theory]
    [InlineData(4, StatoGioco.Pronto)]
    [InlineData(6, StatoGioco.DaAggiornare)]
    [InlineData(14, StatoGioco.DaAggiornare)]
    [InlineData(2, StatoGioco.InArrivo)]
    [InlineData(1026, StatoGioco.InArrivo)]
    [InlineData(1030, StatoGioco.InArrivo)]
    [InlineData(1048576 + 1026, StatoGioco.InArrivo)]
    [InlineData(518, StatoGioco.InPausa)]
    [InlineData(1538, StatoGioco.InPausa)]
    // Chi presta solo dei file: FINAL FANTASY XIV sotto la prova gratuita, Half-Life sotto un suo server, SpellForce 3 Versus Edition
    [InlineData(66, StatoGioco.Assente)]
    [InlineData(68, StatoGioco.Assente)]
    [InlineData(70, StatoGioco.Assente)]
    public void Capisce_lo_stato(long somma, StatoGioco atteso) => Assert.Equal(atteso, Steam.Stato(somma, ceUnAggiornamento: true));

    [Theory]
    // Satisfactory con un aggiornamento programmato
    [InlineData("13812009", "14519683", "1717388325", "417135344", "0", StatoGioco.DaAggiornare)]
    // Skyrim con «Aggiorna questo gioco solo quando lo avvio»: l'ora non c'è, la versione sì
    [InlineData("7736861", "9521833", "0", "0", "0", StatoGioco.DaAggiornare)]
    // Una scheda di qualche anno fa, quando la versione da raggiungere non si scriveva
    [InlineData("7736861", "", "0", "29939932", "0", StatoGioco.DaAggiornare)]
    // Il segno è rimasto acceso e basta: in Steam non c'è niente in coda
    [InlineData("8965612", "8965612", "0", "1209823344", "1209823344", StatoGioco.Pronto)]
    [InlineData("8965612", "0", "0", "0", "0", StatoGioco.Pronto)]
    public void Un_aggiornamento_c_e_solo_se_steam_ha_qualcosa_da_scaricare(string questa, string nuova, string quando, string tutti, string presi, StatoGioco atteso)
    {
        using var finto = new SteamFinto();
        SteamFinto.Gioco(finto.Radice, 526870, "Satisfactory", 6, $"""
            "buildid" "{questa}" "TargetBuildID" "{nuova}" "ScheduledAutoUpdate" "{quando}" "BytesToDownload" "{tutti}" "BytesDownloaded" "{presi}"
            """);
        var righe = new List<string>();
        Assert.Equal(atteso, new Steam(finto.Radice).Installati(righe.Add).Single(g => g.Id == 526870).Stato);
        Assert.Contains(righe, r => r.StartsWith("526870 Satisfactory: ", StringComparison.Ordinal) && r.Contains($"buildid {questa}", StringComparison.Ordinal));
    }

    [Fact]
    public void Sa_chi_gioca_e_quanto()
    {
        using var finto = new SteamFinto();
        var steam = new Steam(finto.Radice);
        var ultima = steam.Chi();
        Assert.Equal(new Persona(4, "Neferion"), ultima);
        Assert.Equal(new Persona(1, "Prima"), steam.Chi(1));
        Assert.Equal(new Partite(2520, 90, 1798000000), steam.Partite(ultima)[730]);
        Assert.Empty(steam.Partite(steam.Chi(1)));
        // Giocati, più quelli con la copertina; non chi ha solo un salvataggio sincronizzato
        Assert.Equal([620, 730, 39210, 1091500], steam.InLibreria(ultima).Order());
    }

    [Fact]
    public void La_copertina_scelta_dalla_persona_vince()
    {
        using var finto = new SteamFinto();
        var steam = new Steam(finto.Radice);
        var io = steam.Chi();
        Assert.EndsWith("1091500p.png", steam.Trova(Immagine.Copertina, 1091500, io));
        Assert.EndsWith("library_600x900.jpg", steam.Trova(Immagine.Copertina, 1091500, null));
        Assert.EndsWith("logo.png", steam.Trova(Immagine.Logo, 1091500, io));
        Assert.Null(steam.Trova(Immagine.Logo, 1091500, io, soloMia: true));
        Assert.EndsWith("620_library_hero.jpg", steam.Trova(Immagine.Sfondo, 620, io));
        Assert.Null(steam.Trova(Immagine.Copertina, 5, io));
    }

    [Fact]
    public void Si_accorge_quando_cambia_qualcosa()
    {
        using var finto = new SteamFinto();
        var steam = new Steam(finto.Radice);
        var prima = steam.Impronta();
        Assert.Equal(prima, steam.Impronta());
        SteamFinto.Gioco(finto.Radice, 400, "Portal", 4);
        Assert.NotEqual(prima, steam.Impronta());
    }

    [Fact]
    public void Senza_steam_non_si_rompe()
    {
        Assert.False(Steam.CiSta(null));
        Assert.False(Steam.CiSta("/non/esiste"));
        var steam = new Steam("/non/esiste");
        Assert.Empty(steam.Installati());
        Assert.Null(steam.Chi());
        Assert.Empty(steam.InLibreria(null));
    }
}
