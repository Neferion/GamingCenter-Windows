using GamingCenter.Motore;

namespace GamingCenter.Prove;

/// <summary>I nomi veri di giochi e cartelle, scritti come li scrivono Steam, NVIDIA, Xbox Game Bar e i giochi stessi.</summary>
public class ProveNomi
{
    private static readonly Nomi Nomi = new([
        (730, "Counter-Strike 2", "Counter-Strike Global Offensive"),
        (292030, "The Witcher 3: Wild Hunt", null),
        (1091500, "Cyberpunk 2077", "Cyberpunk 2077"),
        (39210, "FINAL FANTASY XIV Online", "FINAL FANTASY XIV Online"),
        (1086940, "Baldur's Gate 3", "Baldurs Gate 3"),
        (1245620, "ELDEN RING", "ELDEN RING"),
        (400, "Portal", "Portal"),
        (72850, "The Elder Scrolls V: Skyrim", "Skyrim"),
        (489830, "The Elder Scrolls V: Skyrim Special Edition", "Skyrim Special Edition"),
        (1938090, "Call of Duty®", "Call of Duty HQ"),
        (1985810, "Call of Duty®: Black Ops Cold War", null),
        (48700, "Mount & Blade: Warband", null),
        (261550, "Mount & Blade II: Bannerlord", null),
        (1145360, "Hades", "Hades"),
        (220, "Half-Life 2", "Half-Life 2"),
        (999, "Pokémon™ Finto: Rosso", null),
    ]);

    [Theory]
    [InlineData("Counter-strike 2", 730)]
    [InlineData("Counter-strike  Global Offensive", 730)]
    [InlineData("The Witcher 3", 292030)]
    [InlineData("The Witcher 3  Wild Hunt", 292030)]
    [InlineData("FINAL FANTASY XIV - A Realm Reborn", 39210)]
    [InlineData("Baldurs Gate 3", 1086940)]
    [InlineData("Baldur's Gate 3", 1086940)]
    [InlineData("Skyrim", 72850)]
    [InlineData("Skyrim Special Edition", 489830)]
    [InlineData("Call of Duty", 1938090)]
    [InlineData("Call of Duty Black Ops Cold War", 1985810)]
    [InlineData("POKEMON FINTO", 999)]
    public void Riconosce(string cartella, int gioco) => Assert.Equal(gioco, Nomi.Di(cartella));

    [Theory]
    [InlineData("Portal 2")]
    [InlineData("Hades II")]
    [InlineData("Half-Life")]
    [InlineData("Elden Ring Nightreign")]
    [InlineData("Vacanze 2025")]
    [InlineData("2077")]
    [InlineData("")]
    public void Nel_dubbio_non_sceglie(string cartella) => Assert.Equal(0, Nomi.Di(cartella));

    [Fact]
    public void Se_due_giochi_si_chiamano_uguale_non_ne_sceglie_nessuno() =>
        Assert.Equal(0, new Nomi([(1, "Doppio: Uno", null), (2, "Doppio: Due", null)]).Di("Doppio"));

    [Theory]
    [InlineData("Cyberpunk 2077 (C) 2020 by CD Projekt RED 2026-03-10 21-33-12.png", 1091500)]
    [InlineData("ELDEN RING™ 25_12_2026 18_33_12.png", 1245620)]
    [InlineData("Baldur's Gate 3 (3840x2160) - (Vulkan) 2026-12-27 22-15-33.png", 1086940)]
    [InlineData("Counter-strike 2 Screenshot 2026.12.25 - 10.11.12.34.png", 730)]
    [InlineData("Portal 12_25_2026 10_11_12 PM.png", 400)]
    [InlineData("Portal 2 12_25_2026 10_11_12 PM.png", 0)]
    [InlineData("Blocco note 2026-12-27 22-15-33.png", 0)]
    public void Riconosce_dal_nome_del_file(string file, int gioco) => Assert.Equal(gioco, Nomi.DiFile(file));
}
