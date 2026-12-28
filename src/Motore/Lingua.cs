using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace GamingCenter.Motore;

/// <summary>
/// Italiano e inglese. Nel codice le frasi sono scritte in italiano, con Dico; inglese.json dice come si dicono in inglese.
/// Quello che resta scritto da qualche parte, come il motivo di un errore, è un Detto: cambiando lingua cambia anche lui.
/// </summary>
public static class Lingua
{
    public const string Italiano = "it";
    public const string Inglese = "en";

    private static readonly Dictionary<string, string> parole = Leggi();
    private static volatile string codice = Italiano;

    /// <summary>La lingua di adesso: it o en.</summary>
    public static string Codice => codice;

    public static bool InInglese => codice == Inglese;

    /// <summary>L'italiano, e come si dice in inglese.</summary>
    public static IReadOnlyDictionary<string, string> Parole => parole;

    /// <summary>Come si scrivono date e numeri. In inglese dipende da dove si è: negli Stati Uniti il mese viene prima del giorno.</summary>
    public static CultureInfo Modi => ModiDi(codice);

    /// <summary>Quella di questo Windows, finché la persona non sceglie. GC_LINGUA serve alle prove.</summary>
    public static string DiWindows =>
        (Environment.GetEnvironmentVariable("GC_LINGUA") ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == Italiano ? Italiano : Inglese;

    /// <summary>Il Paese impostato in Windows, per i prezzi e le classifiche: IT, US. Se non si capisce, quello della lingua.</summary>
    public static string Paese
    {
        get
        {
            try
            {
                return RegionInfo.CurrentRegion.TwoLetterISORegionName is [>= 'A' and <= 'Z', >= 'A' and <= 'Z'] qui && qui != "IV" ? qui : InInglese ? "US" : "IT";
            }
            catch (ArgumentException)
            {
                return InInglese ? "US" : "IT";
            }
        }
    }

    public static void Parla(string quale) => codice = quale == Italiano ? Italiano : Inglese;

    public static Detto Dico(string frase) => new(frase, parole.GetValueOrDefault(frase, frase));

    public static Detto Dico(Frase frase) => frase.Detta();

    internal static CultureInfo ModiDi(string lingua) =>
        CultureInfo.GetCultureInfo(lingua == Italiano ? "it-IT" : Paese is "US" or "CA" or "PH" ? "en-US" : "en-GB");

    private static Dictionary<string, string> Leggi()
    {
        using var flusso = typeof(Lingua).Assembly.GetManifestResourceStream("inglese.json")!;
        var insieme = new Dictionary<string, string>();
        // I gruppi servono solo a chi legge il file: una frase si traduce sempre allo stesso modo
        foreach (var (italiano, inglese) in JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(flusso)!.Values.SelectMany(g => g))
        {
            insieme.Add(italiano, inglese);
        }
        return insieme;
    }
}

/// <summary>Una frase nelle due lingue. Si legge in quella di adesso, anche se quando è stata detta era l'altra.</summary>
[JsonConverter(typeof(InJson))]
public sealed record Detto(string Italiano, string Inglese)
{
    public override string ToString() => Lingua.InInglese ? Inglese : Italiano;

    public static implicit operator string(Detto detto) => detto.ToString();

    /// <summary>Un nome, che si dice uguale dappertutto.</summary>
    public static Detto Nome(string nome) => new(nome, nome);

    public static Detto operator +(Detto prima, Detto poi) => new(prima.Italiano + poi.Italiano, prima.Inglese + poi.Inglese);

    /// <summary>Alla finestra arriva solo la sua lingua.</summary>
    private sealed class InJson : JsonConverter<Detto>
    {
        public override Detto Read(ref Utf8JsonReader lettore, Type tipo, JsonSerializerOptions modi) =>
            lettore.GetString() is { } testo ? new Detto(testo, testo) : throw new JsonException();

        public override void Write(Utf8JsonWriter penna, Detto detto, JsonSerializerOptions modi) => penna.WriteStringValue(detto.ToString());
    }
}

/// <summary>
/// Una frase con dentro dei pezzi che cambiano: il compilatore la passa a Dico ancora smontata, così si traduce il modello,
/// "Non trovo {0} nel menu Start", e poi si rimettono i pezzi.
/// </summary>
[InterpolatedStringHandler]
public readonly partial struct Frase(int lettere, int buchi)
{
    private readonly StringBuilder modello = new(lettere + buchi * 3);
    private readonly List<Detto> pezzi = new(buchi);

    public void AppendLiteral(string testo) => modello.Append(testo);

    public void AppendFormatted(Detto pezzo) => Metti(pezzo);

    // Il nome «format» lo vuole il compilatore
    public void AppendFormatted<T>(T pezzo, string? format = null) => Metti(new Detto(Scritto(pezzo, format, Lingua.Italiano), Scritto(pezzo, format, Lingua.Inglese)));

    internal Detto Detta()
    {
        var italiano = modello.ToString();
        return new Detto(Riempi(italiano, p => p.Italiano), Riempi(Lingua.Parole.GetValueOrDefault(italiano, italiano), p => p.Inglese));
    }

    private static string Scritto<T>(T pezzo, string? come, string lingua) =>
        pezzo is IFormattable numero ? numero.ToString(come, Lingua.ModiDi(lingua)) : pezzo?.ToString() ?? "";

    private void Metti(Detto pezzo)
    {
        modello.Append('{').Append(pezzi.Count).Append('}');
        pezzi.Add(pezzo);
    }

    // Tutti in un colpo: un nome può avere dentro delle graffe anche lui
    private string Riempi(string frase, Func<Detto, string> quale)
    {
        var questi = pezzi;
        return Buco().Replace(frase, buco => quale(questi[buco.ValueSpan[1] - '0']));
    }

    [GeneratedRegex(@"\{\d\}")]
    private static partial Regex Buco();
}
