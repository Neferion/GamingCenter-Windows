using System.Globalization;
using System.Text;
using System.Text.Json;

namespace GamingCenter.Motore;

/// <summary>
/// Un programma del catalogo. Le voci stanno in catalogo.json, una per riga: per aggiungerne una basta scriverla lì.
/// </summary>
public sealed record Programma
{
    public required string Id { get; init; }
    public required string Nome { get; init; }
    public required string Testo { get; init; }

    /// <summary>L'identificativo su winget. Senza, il programma si prende dal suo sito o dal Microsoft Store.</summary>
    public string? Winget { get; init; }

    /// <summary>Il numero sul Microsoft Store, per quello che winget non può installare.</summary>
    public string? Negozio { get; init; }

    /// <summary>Un servizio che vive nel browser: non si installa, si apre.</summary>
    public string? Pagina { get; init; }

    /// <summary>Come si chiama nel menu Start. L'asterisco vale per qualunque seguito.</summary>
    public string[] Avvio { get; init; } = [];

    /// <summary>Il comando che winget crea per i programmi senza voce nel menu Start.</summary>
    public string? Comando { get; init; }

    /// <summary>Dove finisce il programma, per i pochi che non si mettono né nel menu Start né fra i comandi.</summary>
    public string? File { get; init; }

    /// <summary>Dove installarlo, per i pochi che non sanno scegliere da soli.</summary>
    public string? Cartella { get; init; }

    /// <summary>
    /// Si aggiorna da solo: su winget è segnato RequireExplicitUpgrade o UpgradeBehavior: deny, e la versione che winget legge
    /// resta indietro. Segnalarla sarebbe un falso allarme.
    /// </summary>
    public bool DaSolo { get; init; }

    /// <summary>Cosa si perde a disinstallarlo, quando non è solo lui.</summary>
    public string? Perdi { get; init; }

    /// <summary>Giochi e parole che portano qui, nella ricerca.</summary>
    public string Cerca { get; init; } = "";

    public required string Sito { get; init; }

    /// <summary>Dove chi lo fa, o Flathub per lui, pubblica il logo.</summary>
    public string? Logo { get; init; }

    /// <summary>Si mostra solo a chi ha una scheda video di questa marca: nvidia, amd o intel.</summary>
    public string? Scheda { get; init; }
}

public sealed record Gruppo(string Titolo, string? Testo, Programma[] Programmi);

public sealed record Sezione(string Id, string Titolo, string Testo, Gruppo[] Gruppi);

public sealed class Catalogo
{
    private readonly Dictionary<string, Programma> programmi;

    private Catalogo(Sezione[] sezioni)
    {
        Sezioni = sezioni;
        programmi = Tutti.ToDictionary(p => p.Id);
    }

    public IReadOnlyList<Sezione> Sezioni { get; }

    public IEnumerable<Programma> Tutti => Sezioni.SelectMany(s => s.Gruppi).SelectMany(g => g.Programmi);

    public Programma? Trova(string id) => programmi.GetValueOrDefault(id);

    public static Catalogo Carica()
    {
        using var flusso = typeof(Catalogo).Assembly.GetManifestResourceStream("catalogo.json")!;
        return Leggi(flusso);
    }

    public static Catalogo Leggi(Stream flusso) =>
        new(JsonSerializer.Deserialize<Contenuto>(flusso, Dati.Json)!.Sezioni);

    /// <summary>
    /// Da "fortnite" a Epic Games e GeForce NOW. Conta prima il nome, poi le parole chiave, poi la descrizione.
    /// </summary>
    public IReadOnlyList<Programma> Cerca(string testo)
    {
        var parole = Semplice(testo).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parole.Length == 0)
        {
            return [];
        }
        return [.. Tutti
            .Select(p => (Programma: p, Punti: parole.Select(parola => Punti(p, parola)).DefaultIfEmpty(0).Min()))
            .Where(x => x.Punti > 0)
            .OrderByDescending(x => x.Punti)
            .Select(x => x.Programma)];
    }

    /// <summary>Se una voce del menu Start è quella di un programma: "OBS Studio*" vale per "OBS Studio (64bit)".</summary>
    public static bool Corrisponde(string modello, string nome)
    {
        var pezzi = modello.Split('*');
        if (pezzi.Length == 1)
        {
            return nome.Equals(modello, StringComparison.OrdinalIgnoreCase);
        }
        if (!nome.StartsWith(pezzi[0], StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        var qui = pezzi[0].Length;
        foreach (var pezzo in pezzi.Skip(1))
        {
            var trovato = nome.IndexOf(pezzo, qui, StringComparison.OrdinalIgnoreCase);
            if (trovato < 0)
            {
                return false;
            }
            qui = trovato + pezzo.Length;
        }
        return pezzi[^1].Length == 0 || qui == nome.Length;
    }

    /// <summary>Minuscole, senza accenti e senza segni: "Baldur's Gate" e "baldurs gate" diventano uguali.</summary>
    public static string Semplice(string testo)
    {
        var pulito = new StringBuilder(testo.Length);
        foreach (var c in testo.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c is '\'' or '’' or '™' or '®' or '©')
            {
                continue;
            }
            pulito.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return string.Join(' ', pulito.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static int Punti(Programma p, string parola)
    {
        var nome = Semplice(p.Nome);
        if (nome.StartsWith(parola, StringComparison.Ordinal))
        {
            return 4;
        }
        if ($" {nome}".Contains($" {parola}", StringComparison.Ordinal))
        {
            return 3;
        }
        if ($" {Semplice(p.Cerca)}".Contains($" {parola}", StringComparison.Ordinal))
        {
            return 2;
        }
        return parola.Length > 3 && $" {Semplice(p.Testo)}".Contains($" {parola}", StringComparison.Ordinal) ? 1 : 0;
    }

    private sealed record Contenuto(Sezione[] Sezioni);
}
