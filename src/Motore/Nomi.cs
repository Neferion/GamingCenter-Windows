using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GamingCenter.Motore;

/// <summary>
/// Capisce di che gioco è una cartella, o uno screenshot, da come si chiama. Ognuno scrive i nomi a modo suo: senza due punti, senza ™,
/// a volte solo il pezzo prima della lineetta. Nel dubbio non sceglie: meglio niente che gli screenshot nel gioco sbagliato.
/// </summary>
public sealed partial class Nomi
{
    // Quanto ci si può fidare di un modo di chiamare un gioco
    private const int Intero = 4;
    private const int Accorciato = 3;
    private const int Prima = 2;
    private const int Dopo = 1;

    private readonly Dictionary<string, List<(int Id, int Peso)>> noti = [];

    /// <summary>Di ogni gioco servono il nome e la cartella in cui è installato, che spesso è scritta come la scrive chi salva gli screenshot.</summary>
    public Nomi(IEnumerable<(int Id, string Nome, string? Cartella)> giochi)
    {
        foreach (var (id, nome, cartella) in giochi)
        {
            Segna(nome, id, Intero);
            Segna(cartella, id, Intero);
            Segna(InPiu().Replace(nome, ""), id, Accorciato);
            var pezzi = Lineette().Split(nome);
            if (pezzi.Length > 1)
            {
                Segna(pezzi[0], id, Prima);
                Segna(pezzi[^1], id, Dopo);
            }
        }
    }

    /// <summary>Il gioco di una cartella che si chiama così, o 0 se non si capisce.</summary>
    public int Di(string nome)
    {
        if (Cerca(nome, Dopo) is { } trovato)
        {
            return trovato;
        }
        // «FINAL FANTASY XIV - A Realm Reborn», o il titolo di una finestra con dietro il copyright
        var pezzi = Lineette().Split(nome);
        return pezzi.Length > 1 ? Cerca(pezzi[0], Accorciato) ?? 0 : 0;
    }

    /// <summary>Come sopra, da un file che si chiama con il titolo del gioco e poi la data.</summary>
    public int DiFile(string file) => Di(Data().Replace(Path.GetFileNameWithoutExtension(file), ""));

    private void Segna(string? nome, int id, int peso)
    {
        var chiave = Chiave(nome);
        // Con due lettere si sbaglia facilmente, e un numero da solo non è un nome
        if (chiave.Length < 3 || chiave.All(char.IsDigit))
        {
            return;
        }
        if (!noti.TryGetValue(chiave, out var chi))
        {
            noti[chiave] = chi = [];
        }
        chi.Add((id, peso));
    }

    /// <summary>Null se nessuno si chiama così, 0 se sono in più d'uno.</summary>
    private int? Cerca(string nome, int almeno)
    {
        if (!noti.TryGetValue(Chiave(nome), out var chi) || chi.Max(c => c.Peso) is var peso && peso < almeno)
        {
            return null;
        }
        var migliori = chi.Where(c => c.Peso == peso).Select(c => c.Id).Distinct().ToList();
        return migliori.Count == 1 ? migliori[0] : 0;
    }

    /// <summary>Solo lettere e cifre, minuscole e senza accenti, e senza l'articolo davanti.</summary>
    private static string Chiave(string? nome)
    {
        var pulito = new StringBuilder();
        foreach (var c in Articolo().Replace(nome ?? "", "").Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                pulito.Append(char.ToLowerInvariant(c));
            }
        }
        return pulito.ToString();
    }

    [GeneratedRegex(@"^\s*the\s+", RegexOptions.IgnoreCase)]
    private static partial Regex Articolo();

    // Una lineetta conta solo fra due spazi: Half-Life è una parola sola
    [GeneratedRegex(@"\s*[:(\[|©]\s*|\s+[-–—]\s+")]
    private static partial Regex Lineette();

    [GeneratedRegex(@"(\s+(online|remastered|remake|hd|beta|demo|playtest|legacy|enhanced|director.?s cut|(game of the year|goty)(\s+edition)?|(\S+\s+)?edition))+\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex InPiu();

    [GeneratedRegex(@"[\s_-]*(screenshot\s*)?\d{1,4}[-_./]\d{1,2}[-_./]\d{1,4}.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Data();
}
