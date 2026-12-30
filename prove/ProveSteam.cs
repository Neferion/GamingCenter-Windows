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
        // Li mette Linux, se usa lo stesso disco
        Gioco(Altro, 1493710, "Proton Experimental", 1538);
        Gioco(Altro, 4183110, "Steam Linux Runtime 4.0", 1538);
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
        Assert.Equal(StatoGioco.InCoda, giochi[570].Stato);
        // A che punto è lo sa solo Steam: sul disco il numero può essere vecchio
        Assert.Null(giochi[570].Avanzamento);
        Assert.Equal(Path.Combine(finto.Altro, "steamapps", "common", "Cyberpunk 2077"), giochi[1091500].Cartella);
    }

    [Theory]
    [InlineData(4, StatoGioco.Pronto)]
    [InlineData(6, StatoGioco.DaAggiornare)]
    [InlineData(14, StatoGioco.DaAggiornare)]
    // Cominciato non vuol dire che stia scaricando: lo è solo se Steam ci sta lavorando
    [InlineData(2, StatoGioco.InCoda)]
    [InlineData(1026, StatoGioco.InCoda)]
    [InlineData(1030, StatoGioco.DaAggiornare)]
    [InlineData(1026 + 8, StatoGioco.InCoda)]
    [InlineData(1026 + 8 + 256, StatoGioco.InArrivo)]
    [InlineData(1030 + 8 + 256, StatoGioco.InArrivo)]
    // Quando si apre un gioco Steam gira un attimo, ma non c'è niente da scaricare
    [InlineData(4 + 8 + 256, StatoGioco.Pronto)]
    [InlineData(1, StatoGioco.Assente)]
    [InlineData(0, StatoGioco.Assente)]
    [InlineData(518, StatoGioco.InPausa)]
    [InlineData(1538, StatoGioco.InPausa)]
    // Chi presta solo dei file: FINAL FANTASY XIV sotto la prova gratuita, Half-Life sotto un suo server, SpellForce 3 Versus Edition
    [InlineData(66, StatoGioco.Assente)]
    [InlineData(68, StatoGioco.Assente)]
    [InlineData(70, StatoGioco.Assente)]
    public void Capisce_lo_stato(long somma, StatoGioco atteso) => Assert.Equal(atteso, Steam.Stato(somma, ceUnAggiornamento: true));

    /// <summary>Con Steam aperto conta quello che sta facendo, non quello che era scritto sul disco.</summary>
    [Fact]
    public void Con_steam_aperto_conta_la_diretta()
    {
        using var finto = new SteamFinto();
        SteamFinto.Gioco(finto.Radice, 1142710, "Total War: WARHAMMER III", 1030, "\"BytesToDownload\" \"7200000\" \"BytesDownloaded\" \"0\"");
        var steam = new Steam(finto.Radice);
        Installato Gioco(bool aperto, int id) => steam.Installati(aperto).Single(g => g.Id == id);
        void Scrive(params string[] stati)
        {
            finto.Scrivi("logs/content_log.txt", string.Concat(["[2026-12-30 18:16:00] Client version: 1797911874\n", .. stati.Select(s => $"[2026-12-30 18:16:01] AppID {s}\n")]));
            steam.Diretta.Leggi();
        }

        // Steam chiuso a metà: qualcosa resta da fare, ma nessuno sta scaricando
        Scrive("1142710 state changed : Update Required,Fully Installed,Update Queued,Update Running,Update Started,", "570 state changed : Update Required,Update Queued,");
        Assert.Equal(StatoGioco.DaAggiornare, Gioco(false, 1142710).Stato);
        Assert.Equal(StatoGioco.InCoda, Gioco(false, 570).Stato);

        Assert.Equal((StatoGioco.InArrivo, null, 7200000), (Gioco(true, 1142710).Stato, Gioco(true, 1142710).Avanzamento, Gioco(true, 1142710).Peso));
        Assert.Equal(StatoGioco.InCoda, Gioco(true, 570).Stato);

        // Finito: Steam lo dice nel diario prima ancora di riscrivere la scheda
        Scrive("1142710 state changed : Fully Installed,", "570 state changed : Update Required,Update Paused,Update Started,");
        Assert.Equal(StatoGioco.Pronto, Gioco(true, 1142710).Stato);
        Assert.Equal((StatoGioco.InPausa, 0.25), (Gioco(true, 570).Stato, Gioco(true, 570).Avanzamento));

        // Messo in pausa prima ancora di sapere quanto c'è da scaricare
        SteamFinto.Gioco(finto.Radice, 1142710, "Total War: WARHAMMER III", 1542, "\"BytesToDownload\" \"0\" \"BytesDownloaded\" \"0\"");
        Scrive("1142710 state changed : Update Required,Fully Installed,Update Paused,Update Started,");
        Assert.Equal((StatoGioco.InPausa, null), (Gioco(true, 1142710).Stato, Gioco(true, 1142710).Avanzamento));
        Assert.Equal(StatoGioco.Pronto, Gioco(false, 1142710).Stato);
    }

    [Theory]
    [InlineData("Proton 3.7")]
    [InlineData("Proton 11.0")]
    [InlineData("Proton Experimental")]
    [InlineData("Proton Hotfix")]
    [InlineData("Proton Next")]
    [InlineData("Proton BattlEye Runtime")]
    [InlineData("Proton EasyAntiCheat Runtime")]
    [InlineData("Steam Linux Runtime 3.0 (sniper)")]
    [InlineData("Steam Linux Runtime 4.0 - Arm64")]
    [InlineData("Proton Pulse", true)]
    [InlineData("Protonovus: Assault", true)]
    public void Quello_che_serve_a_linux_non_e_un_gioco(string nome, bool eUnGioco = false)
    {
        using var finto = new SteamFinto();
        SteamFinto.Gioco(finto.Radice, 4242, nome, 4);
        Assert.Equal(eUnGioco, new Steam(finto.Radice).Installati().Any(g => g.Id == 4242));
    }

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
    // Lo Steam di Linux l'aveva cominciato, e qui non serve: è successo con Total War: WARHAMMER III
    [InlineData("21210000", "21210000", "0", "0", "0", StatoGioco.Pronto, 1030)]
    [InlineData("21210000", "21210000", "0", "0", "0", StatoGioco.Pronto, 1542)]
    [InlineData("21210000", "21330000", "0", "0", "0", StatoGioco.DaAggiornare, 1030)]
    public void Un_aggiornamento_c_e_solo_se_steam_ha_qualcosa_da_scaricare(string questa, string nuova, string quando, string tutti, string presi, StatoGioco atteso, int stato = 6)
    {
        using var finto = new SteamFinto();
        SteamFinto.Gioco(finto.Radice, 526870, "Satisfactory", stato, $"""
            "buildid" "{questa}" "TargetBuildID" "{nuova}" "ScheduledAutoUpdate" "{quando}" "BytesToDownload" "{tutti}" "BytesDownloaded" "{presi}"
            """);
        var righe = new List<string>();
        Assert.Equal(atteso, new Steam(finto.Radice).Installati(racconta: righe.Add).Single(g => g.Id == 526870).Stato);
        Assert.Contains(righe, r => r.StartsWith("526870 Satisfactory: ", StringComparison.Ordinal) && r.Contains($"buildid {questa}", StringComparison.Ordinal));
    }

    /// <summary>Le sezioni della pagina Download di Steam. La diretta è quello che ha scritto nel suo diario da quando è aperto, se ha scritto qualcosa.</summary>
    [Theory]
    // «A seguire»
    [InlineData("0", "0", "Update Required,Fully Installed,Update Queued,", Turno.InCoda)]
    // «Programmati»: l'ora sta nella scheda, e nel diario finché Steam non la scrive
    [InlineData("1717388325", "0", null, Turno.Programmato, 1717388325)]
    [InlineData("1717388325", "0", "Update Required,Fully Installed, (Update delayed for 364250 secs)", Turno.Programmato, 1717388325)]
    [InlineData("0", "0", "Update Required,Fully Installed, (Update delayed for 364250 secs)", Turno.Programmato, 364250)]
    // Programmato, e poi fatto partire a mano: finisce in coda
    [InlineData("1717388325", "0", "Update Required,Fully Installed,Update Queued, (Update delayed for 362887 secs)", Turno.InCoda)]
    // «Non programmati»
    [InlineData("0", "0", null, Turno.Fuori)]
    [InlineData("0", "0", "Update Required,Fully Installed,", Turno.Fuori)]
    // «Aspetta che avvii il gioco»: l'ora c'è, ma Steam non la rispetta
    [InlineData("0", "1", null, Turno.AllAvvio)]
    [InlineData("1717388325", "1", "Update Required,Fully Installed, (Update delayed for 364250 secs)", Turno.AllAvvio)]
    [InlineData("1717388325", "1", "Update Required,Fully Installed,Update Queued,", Turno.InCoda)]
    // Finito, anche se la scheda non è ancora stata riscritta
    [InlineData("1717388325", "0", "Fully Installed,", Turno.Nessuno, 0, StatoGioco.Pronto)]
    // Lo sta facendo: non aspetta più niente
    [InlineData("1717388325", "0", "Update Required,Fully Installed,Update Queued,Update Running,Update Started,", Turno.Nessuno, 0, StatoGioco.InArrivo)]
    public void Un_aggiornamento_sta_dove_lo_mette_steam(string fissata, string scelta, string? diretta, Turno atteso, long quando = 0, StatoGioco stato = StatoGioco.DaAggiornare)
    {
        using var finto = new SteamFinto();
        SteamFinto.Gioco(finto.Radice, 1142710, "Total War: WARHAMMER III", 1030, $"""
            "buildid" "21210000" "TargetBuildID" "21330000" "AutoUpdateBehavior" "{scelta}" "ScheduledAutoUpdate" "{fissata}"
            """);
        finto.Scrivi("logs/content_log.txt", "[2026-12-30 18:16:00] Client version: 1797911874\n" +
            (diretta is null ? "" : $"[2026-12-30 18:16:01] AppID 1142710 state changed : {diretta}\n"));
        var steam = new Steam(finto.Radice);
        steam.Diretta.Leggi();
        var righe = new List<string>();
        var gioco = steam.Installati(aperto: true, righe.Add).Single(g => g.Id == 1142710);
        // Un numero piccolo sono i secondi di ritardo, contati dalla riga del diario
        var ora = quando is > 0 and < 1_000_000 ? new DateTimeOffset(new DateTime(2026, 12, 30, 18, 16, 1, DateTimeKind.Local)).ToUnixTimeSeconds() + quando : quando;
        Assert.Equal((stato, atteso, ora), (gioco.Stato, gioco.Turno, gioco.Quando));
        Assert.Equal(atteso is Turno.Programmato, righe.Exists(r => r.Contains("da aggiornare, programmato per 20", StringComparison.Ordinal)));
    }

    /// <summary>Con Steam chiuso niente è in coda: si sa solo se aveva un'ora fissata.</summary>
    [Fact]
    public void Con_steam_chiuso_niente_e_in_coda()
    {
        using var finto = new SteamFinto();
        SteamFinto.Gioco(finto.Radice, 1142710, "Total War: WARHAMMER III", 6, "\"TargetBuildID\" \"17\" \"ScheduledAutoUpdate\" \"1717388325\"");
        finto.Scrivi("logs/content_log.txt", "[2026-12-30 18:16:01] AppID 1091500 state changed : Update Required,Fully Installed,Update Queued,\n");
        var steam = new Steam(finto.Radice);
        steam.Diretta.Leggi();
        var giochi = steam.Installati().ToDictionary(g => g.Id);
        Assert.Equal((Turno.Programmato, 1717388325), (giochi[1142710].Turno, giochi[1142710].Quando));
        Assert.Equal((StatoGioco.DaAggiornare, Turno.Nessuno), (giochi[1091500].Stato, giochi[1091500].Turno));
        Assert.Equal((StatoGioco.InCoda, Turno.Nessuno), (giochi[570].Stato, giochi[570].Turno));
        Assert.Equal((StatoGioco.Pronto, Turno.Nessuno), (giochi[730].Stato, giochi[730].Turno));
    }

    /// <summary>Provato con SteamCMD: se due librerie hanno la scheda dello stesso gioco vale la prima, e l'altra Steam non la tocca più.</summary>
    [Theory]
    [InlineData(4, StatoGioco.Pronto)]
    [InlineData(1, null)]
    [InlineData(64, null)]
    public void Di_un_gioco_in_due_librerie_conta_la_prima(int stato, StatoGioco? atteso)
    {
        using var finto = new SteamFinto();
        SteamFinto.Gioco(finto.Radice, 1142710, "Total War: WARHAMMER III", stato);
        SteamFinto.Gioco(finto.Altro, 1142710, "Total War: WARHAMMER III", 6, "\"buildid\" \"16\" \"TargetBuildID\" \"17\"");
        var righe = new List<string>();
        var gioco = new Steam(finto.Radice).Installati(racconta: righe.Add).SingleOrDefault(g => g.Id == 1142710);
        Assert.Equal(atteso, gioco?.Stato);
        Assert.True(gioco is null || gioco.Cartella.StartsWith(finto.Radice, StringComparison.Ordinal));
        Assert.Contains(righe, r => r.Contains("è una copia che Steam non guarda", StringComparison.Ordinal) && r.Contains(finto.Altro, StringComparison.Ordinal));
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
