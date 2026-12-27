using System.Text;

namespace GamingCenter.Motore;

/// <summary>
/// I file di testo di Steam: "nome" "valore", oppure "nome" { altre voci }.
/// Steam non distingue maiuscole e minuscole nei nomi, quindi nemmeno qui.
/// </summary>
public sealed class Vdf
{
    private readonly List<Vdf> voci = [];

    private Vdf(string nome, string? valore) => (Nome, Valore) = (nome, valore);

    public string Nome { get; }

    /// <summary>Il testo della voce, o null se è un blocco.</summary>
    public string? Valore { get; }

    public IReadOnlyList<Vdf> Voci => voci;

    public Vdf? this[string nome] => voci.Find(v => v.Nome.Equals(nome, StringComparison.OrdinalIgnoreCase));

    public Vdf? Scendi(params string[] percorso)
    {
        var qui = this;
        foreach (var nome in percorso)
        {
            qui = qui?[nome];
        }
        return qui;
    }

    /// <summary>La prima voce con questo nome, a qualunque profondità: Steam ogni tanto sposta le sue scelte da un blocco all'altro.</summary>
    public Vdf? Ovunque(string nome) => this[nome] ?? voci.Select(v => v.Ovunque(nome)).FirstOrDefault(v => v is not null);

    public string Testo(string nome) => this[nome]?.Valore ?? "";

    public long Numero(string nome) => long.TryParse(Testo(nome), out var numero) ? numero : 0;

    /// <summary>Il blocco che contiene tutto. FormatException se il file è rovinato o tagliato a metà.</summary>
    public static Vdf Leggi(string testo)
    {
        var radice = new Vdf("", null);
        var aperti = new Stack<Vdf>([radice]);
        string? nome = null;
        var i = 0;
        while (Pezzo(testo, ref i, out var parola, out var fraVirgolette))
        {
            if (!fraVirgolette && parola == "{")
            {
                if (nome is null)
                {
                    throw new FormatException($"Un blocco senza nome al punto {i}");
                }
                var blocco = new Vdf(nome, null);
                aperti.Peek().voci.Add(blocco);
                aperti.Push(blocco);
                nome = null;
            }
            else if (!fraVirgolette && parola == "}")
            {
                if (nome is not null || aperti.Count == 1)
                {
                    throw new FormatException($"Una graffa di troppo al punto {i}");
                }
                aperti.Pop();
            }
            else if (!fraVirgolette && parola.StartsWith('['))
            {
                // Condizioni come [$WIN32]: valgono per la voce appena letta, che va bene così
            }
            else if (nome is null)
            {
                nome = parola;
            }
            else
            {
                aperti.Peek().voci.Add(new Vdf(nome, parola));
                nome = null;
            }
        }
        if (nome is not null || aperti.Count > 1)
        {
            throw new FormatException("Il file finisce a metà");
        }
        return radice;
    }

    /// <summary>Legge un file che Steam potrebbe avere aperto. Null se non c'è, è illeggibile o è rovinato.</summary>
    public static Vdf? DaFile(string file)
    {
        try
        {
            using var flusso = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var lettore = new StreamReader(flusso, Encoding.UTF8);
            return Leggi(lettore.ReadToEnd());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            return null;
        }
    }

    private static bool Pezzo(string testo, ref int i, out string parola, out bool fraVirgolette)
    {
        fraVirgolette = false;
        while (i < testo.Length)
        {
            if (char.IsWhiteSpace(testo[i]) || testo[i] == '\uFEFF')
            {
                i++;
            }
            else if (testo[i] == '/' && i + 1 < testo.Length && testo[i + 1] == '/')
            {
                while (i < testo.Length && testo[i] != '\n')
                {
                    i++;
                }
            }
            else
            {
                break;
            }
        }
        if (i >= testo.Length)
        {
            parola = "";
            return false;
        }
        if (testo[i] is '{' or '}')
        {
            parola = testo[i++].ToString();
            return true;
        }
        if (testo[i] == '"')
        {
            fraVirgolette = true;
            parola = FraVirgolette(testo, ref i);
            return true;
        }
        var inizio = i;
        while (i < testo.Length && !char.IsWhiteSpace(testo[i]) && testo[i] is not ('{' or '}' or '"'))
        {
            i++;
        }
        parola = testo[inizio..i];
        return true;
    }

    private static string FraVirgolette(string testo, ref int i)
    {
        var inizio = ++i;
        StringBuilder? pezzi = null;
        for (; i < testo.Length; i++)
        {
            if (testo[i] == '"')
            {
                var fine = i++;
                return pezzi?.Append(testo, inizio, fine - inizio).ToString() ?? testo[inizio..fine];
            }
            if (testo[i] == '\\' && i + 1 < testo.Length)
            {
                pezzi ??= new StringBuilder();
                pezzi.Append(testo, inizio, i - inizio);
                pezzi.Append(testo[++i] switch { 'n' => '\n', 't' => '\t', 'r' => '\r', var c => c });
                inizio = i + 1;
            }
        }
        throw new FormatException("Mancano le virgolette di chiusura");
    }
}
