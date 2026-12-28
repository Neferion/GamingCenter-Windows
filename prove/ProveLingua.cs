using System.Text.Json;
using GamingCenter.Motore;
using static GamingCenter.Motore.Lingua;

namespace GamingCenter.Prove;

/// <summary>La lingua è una per tutto il programma: chi la cambia non può stare insieme alle altre prove.</summary>
[CollectionDefinition(nameof(ProveLingua), DisableParallelization = true)]
public class UnaAllaVolta;

[Collection(nameof(ProveLingua))]
public sealed class ProveLingua : IDisposable
{
    public void Dispose() => Parla(Italiano);

    [Fact]
    public void Una_frase_gia_detta_segue_la_lingua()
    {
        var detta = Dico("Steam chiede di rallentare. Riprova fra qualche minuto.");
        Assert.Equal("Steam chiede di rallentare. Riprova fra qualche minuto.", detta);
        Parla(Inglese);
        Assert.Equal("Steam is asking me to slow down. Try again in a few minutes.", detta);
        Assert.Equal("""{"testo":"Steam is asking me to slow down. Try again in a few minutes."}""", JsonSerializer.Serialize(new { testo = detta }));
    }

    [Fact]
    public void I_pezzi_dentro_una_frase_si_traducono_con_lei()
    {
        var frase = Dico($"A posto: {Dico($"{"Steam"} e {Dico("il driver della scheda video")}")}.");
        Assert.Equal("A posto: Steam e il driver della scheda video.", frase.Italiano);
        Assert.Equal("Ready: Steam and the graphics driver.", frase.Inglese);
        var errore = new Problema($"Winget si è fermato con l'errore 0x{-1978335212:X8}. Riprova. Se succede ancora, i dettagli sono nel diario: lo apri dalle Impostazioni.");
        Assert.Contains("0x8A150014", errore.Testo.Italiano, StringComparison.Ordinal);
        Assert.StartsWith("Winget stopped with error 0x8A150014.", errore.Testo.Inglese, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{1}", "{0}")]
    public void Un_nome_con_le_graffe_non_confonde_i_pezzi(string uno, string altro) =>
        Assert.Equal(new Detto("{1} e {0}", "{1} and {0}"), Dico($"{uno} e {altro}"));

    [Theory]
    [InlineData("it", "it", "it-IT")]
    [InlineData("en", "en", null)]
    [InlineData("de", "en", null)]
    public void Chi_non_parla_italiano_ha_l_inglese(string chiesta, string attesa, string? modi)
    {
        Parla(chiesta);
        Assert.Equal(attesa, Codice);
        Assert.Equal(modi ?? Modi.Name, Modi.Name);
        Assert.StartsWith(attesa, Modi.Name, StringComparison.Ordinal);
    }

    [Fact]
    public void Le_pagine_in_inglese_sono_in_inglese()
    {
        Parla(Inglese);
        var catalogo = Catalogo.Carica("GB");
        Assert.All(catalogo.Tutti, p =>
        {
            Assert.DoesNotMatch(@"/it(-it)?(/|$)|\.it(/|$)", Dico(p.Sito).Inglese.ToLowerInvariant());
            Assert.DoesNotMatch(@"/it(-it)?(/|$)|\.it(/|$)", p.Pagina is null ? "" : Dico(p.Pagina).Inglese.ToLowerInvariant());
        });
    }
}
