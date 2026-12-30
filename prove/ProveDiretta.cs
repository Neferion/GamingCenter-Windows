using GamingCenter.Motore;

namespace GamingCenter.Prove;

/// <summary>Il diario dei download di Steam. Le righe sono quelle vere, scritte da SteamCMD mentre scarica Garry's Mod.</summary>
public sealed class ProveDiretta : IDisposable
{
    private const string Apre = "[2026-12-30 18:26:01] Client version: 1797911874";

    private readonly SteamFinto steam = new();
    private readonly Diretta diretta;

    public ProveDiretta() => diretta = new Diretta(steam.Radice);

    public void Dispose() => steam.Dispose();

    private string File => Path.Combine(steam.Radice, "logs", "content_log.txt");

    private static string Riga(int id, string stato) => $"[2026-12-30 18:26:02] AppID {id} state changed : {stato}";

    private void Scrive(params string[] righe)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.AppendAllText(File, string.Concat(righe.Select(r => r + "\r\n")));
        diretta.Leggi();
    }

    [Fact]
    public void Segue_un_download_dall_inizio_alla_fine()
    {
        Scrive("", "", Apre, "[2026-12-30 18:26:01] Loaded 1 apps from install folder \"C:\\Steam\\steamapps\\appmanifest_*.acf\".");
        Assert.Null(diretta.Somma(4020));
        Scrive(Riga(4020, "Update Required,Update Queued,Update Started,"));
        Assert.Equal(2 + 8 + 1024, diretta.Somma(4020));
        Scrive(Riga(4020, "Update Required,Update Queued,Update Running,Update Started,"),
            "[2026-12-30 18:26:02] AppID 4020 App update changed : Running Update,Downloading,Staging,",
            "[2026-12-30 18:27:09] Current download rate: 416.107 Mbps");
        Assert.Equal(StatoGioco.InArrivo, Steam.Stato(diretta.Somma(4020)!.Value, true));
        Scrive(Riga(4020, "Update Required,Fully Installed,Update Queued,Update Started, (Disk write failure)"), Riga(4020, "Update Required,Fully Installed,Update Paused,Update Started,"));
        Assert.Equal(StatoGioco.InPausa, Steam.Stato(diretta.Somma(4020)!.Value, true));
        Scrive(Riga(4020, "Fully Installed,"));
        Assert.Equal(StatoGioco.Pronto, Steam.Stato(diretta.Somma(4020)!.Value, true));
        Scrive(Riga(4020, "Uninstalled,"));
        Assert.Equal(StatoGioco.Assente, Steam.Stato(diretta.Somma(4020)!.Value, true));
    }

    /// <summary>Le righe sono quelle di uno Steam vero, con un gioco a cui non si gioca da un po'.</summary>
    [Fact]
    public void Un_aggiornamento_rimandato_ha_la_sua_ora_e_non_e_in_coda()
    {
        var ora = new DateTimeOffset(new DateTime(2025, 12, 25, 20, 21, 14, DateTimeKind.Local)).ToUnixTimeSeconds() + 364250;
        Scrive(Apre, "[2025-12-25 20:21:14] AppID 107100 state changed : Update Required,Fully Installed, (Update delayed for 364250 secs)");
        Assert.Equal((2 + 4, ora), (diretta.Somma(107100), diretta.Quando(107100)));
        // I secondi calano, l'ora è sempre quella: la finestra non va svegliata
        var passi = diretta.Passi;
        Scrive("[2025-12-25 20:21:38] AppID 107100 state changed : Update Required,Fully Installed,Prefetching Info, (Update delayed for 364226 secs)",
            "[2025-12-25 20:21:38] AppID 107100 state changed : Update Required,Fully Installed, (Update delayed for 364226 secs)");
        Assert.Equal((ora, passi), (diretta.Quando(107100), diretta.Passi));
        // Lo si fa partire a mano: il motivo di prima resta scritto, ma adesso è in coda
        Scrive("[2025-12-25 20:43:57] AppID 107100 scheduler update : Priority Manual, not played for 50385378 seconds, update disabled for 0 seconds",
            "[2025-12-25 20:43:57] AppID 107100 state changed : Update Required,Fully Installed,Update Queued, (Update delayed for 362887 secs)");
        Assert.Equal(2 + 4 + 8, diretta.Somma(107100));
        Scrive("[2025-12-25 20:44:10] AppID 107100 state changed : Fully Installed,");
        Assert.Equal((4, 0), (diretta.Somma(107100), diretta.Quando(107100)));
        Assert.Equal(0, diretta.Quando(730));
    }

    [Fact]
    public void Quando_steam_si_riapre_non_vale_piu_quello_di_prima()
    {
        Scrive(Apre, Riga(4020, "Update Required,Update Queued,Update Running,Update Started,"));
        var passi = diretta.Passi;
        Scrive(Apre);
        Assert.Null(diretta.Somma(4020));
        Assert.True(diretta.Passi > passi);
    }

    [Fact]
    public void Una_riga_arrivata_a_meta_si_completa_dopo()
    {
        var riga = Riga(4020, "Update Required,Update Queued,Update Running,Update Started,") + "\r\n";
        Scrive(Apre);
        System.IO.File.AppendAllText(File, riga[..60]);
        diretta.Leggi();
        Assert.Null(diretta.Somma(4020));
        System.IO.File.AppendAllText(File, riga[60..]);
        diretta.Leggi();
        Assert.Equal(2 + 8 + 256 + 1024, diretta.Somma(4020));
    }

    [Fact]
    public void Un_diario_nuovo_si_legge_da_capo_anche_se_e_piu_lungo()
    {
        Scrive(Apre, Riga(730, "Update Required,Fully Installed,Update Queued,"));
        System.IO.File.Delete(File);
        Scrive("[2027-01-02 09:00:00] Client version: 1798000000", Riga(570, "Fully Installed,"), Riga(4020, "Update Required,Update Queued,Update Running,Update Started,"));
        Assert.Null(diretta.Somma(730));
        Assert.Equal(4, diretta.Somma(570));
        Assert.Equal(2 + 8 + 256 + 1024, diretta.Somma(4020));
    }

    [Fact]
    public void Di_un_diario_enorme_basta_la_fine()
    {
        Scrive([Apre, .. Enumerable.Repeat("[2026-12-30 18:26:02] HTTPS (SteamCache,317) - cache2-fra1.steamcontent.com: OK", 30_000), Riga(4020, "Fully Installed,")]);
        Assert.Equal(4, diretta.Somma(4020));
    }

    /// <summary>Mentre qualcosa si ripete uguale la finestra non va svegliata.</summary>
    [Fact]
    public void Conta_solo_quello_che_cambia()
    {
        Scrive(Apre, Riga(228980, "Fully Installed,"));
        var passi = diretta.Passi;
        Scrive(Riga(228980, "Fully Installed,"), "[2026-12-30 18:26:02] AppID 228980 scheduler finished : removed from schedule (result No Error, state 0xc)");
        Assert.Equal(passi, diretta.Passi);
    }

    [Fact]
    public void Senza_diario_non_dice_niente()
    {
        diretta.Leggi();
        Assert.Null(diretta.Somma(730));
        Assert.Equal(0, diretta.Passi);
    }
}
