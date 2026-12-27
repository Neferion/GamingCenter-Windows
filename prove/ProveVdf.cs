using GamingCenter.Motore;

namespace GamingCenter.Prove;

public class ProveVdf
{
    [Fact]
    public void Legge_blocchi_valori_e_caratteri_speciali()
    {
        var file = Vdf.Leggi("""
            // un commento
            "AppState"
            {
                "appid"		"1091500"
                "name"		"Il \"gioco\" della città"
                "percorso"	"D:\\Giochi\\Steam"
                nudo        valore
                "solo su windows" "1" [$WIN32]
                "vuoto"     ""
                "UserConfig" { "language" "italian" }
            }
            """);
        var stato = file["appstate"]!;
        Assert.Equal(1091500, stato.Numero("AppID"));
        Assert.Equal("Il \"gioco\" della città", stato.Testo("name"));
        Assert.Equal(@"D:\Giochi\Steam", stato.Testo("percorso"));
        Assert.Equal("valore", stato.Testo("nudo"));
        Assert.Equal("1", stato.Testo("solo su windows"));
        Assert.Equal("", stato.Testo("vuoto"));
        Assert.Equal("italian", file.Scendi("AppState", "UserConfig")!.Testo("language"));
        Assert.Null(file.Scendi("AppState", "non c'è", "language"));
        Assert.Equal(0, stato.Numero("name"));
    }

    [Theory]
    [InlineData("\"a\" { \"b\" \"c\"")]
    [InlineData("\"a\" \"b\" }")]
    [InlineData("{ \"a\" \"b\" }")]
    [InlineData("\"a")]
    [InlineData("\"a\"")]
    public void Un_file_rovinato_si_riconosce(string testo) => Assert.Throws<FormatException>(() => Vdf.Leggi(testo));

    [Fact]
    public void Un_file_vuoto_o_che_manca_non_fa_danni()
    {
        Assert.Empty(Vdf.Leggi("").Voci);
        Assert.Null(Vdf.DaFile("/non/esiste.vdf"));
    }
}
