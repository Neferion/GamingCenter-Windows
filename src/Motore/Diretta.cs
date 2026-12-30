using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GamingCenter.Motore;

/// <summary>
/// Cosa sta facendo Steam adesso, dal suo diario dei download. La scheda di un gioco sul disco non lo dice: lì resta l'ultimo stato scritto,
/// che può essere vecchio se Steam è stato chiuso a metà, o se sullo stesso disco ha lavorato lo Steam di un Linux. Nel diario invece ogni
/// passaggio arriva appena succede.
/// </summary>
public sealed partial class Diretta(string steam)
{
    // Il diario può pesare parecchi MB, e quello che serve sta in fondo
    private const int Coda = 1 << 20;

    // Come li chiama Steam. Gli altri qui non servono
    private static readonly Dictionary<string, long> Nomi = new()
    {
        ["Uninstalled"] = Steam.Uninstalled,
        ["Update Required"] = Steam.UpdateRequired,
        ["Fully Installed"] = Steam.FullyInstalled,
        ["Update Queued"] = Steam.UpdateQueued,
        ["Shared Only"] = Steam.SharedOnly,
        ["Update Running"] = Steam.UpdateRunning,
        ["Update Paused"] = Steam.UpdatePaused,
        ["Update Started"] = Steam.UpdateStarted,
    };

    private readonly string file = Path.Combine(steam, "logs", "content_log.txt");
    private readonly Lock chiave = new();
    private readonly Dictionary<int, (long Somma, long Quando)> stati = [];
    private string inizio = "";
    private string avanzo = "";
    private long letto;

    /// <summary>Cresce ogni volta che cambia lo stato di un gioco.</summary>
    public int Passi { get; private set; }

    /// <summary>Lo stato di un gioco, come somma di StateFlags. Null se da quando è aperto Steam non ne ha ancora parlato.</summary>
    public long? Somma(int id)
    {
        lock (chiave)
        {
            return stati.TryGetValue(id, out var stato) ? stato.Somma : null;
        }
    }

    /// <summary>L'ora che Steam ha fissato per l'aggiornamento di un gioco (secondi dal 1970), oppure 0.</summary>
    public long Quando(int id)
    {
        lock (chiave)
        {
            return stati.GetValueOrDefault(id).Quando;
        }
    }

    /// <summary>Legge le righe nuove. Costa poco, si può chiamare spesso.</summary>
    public void Leggi()
    {
        lock (chiave)
        {
            try
            {
                using var flusso = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                // Ogni tanto Steam mette via il diario e ne comincia uno nuovo: si riconosce da come comincia
                var testa = new byte[32];
                var suo = Encoding.ASCII.GetString(testa, 0, flusso.ReadAtLeast(testa, testa.Length, throwOnEndOfStream: false));
                if (flusso.Length < letto || !suo.StartsWith(inizio, StringComparison.Ordinal))
                {
                    (letto, avanzo) = (0, "");
                    Scorda();
                }
                inizio = suo;
                if (flusso.Length == letto)
                {
                    return;
                }
                flusso.Position = letto == 0 ? Math.Max(0, flusso.Length - Coda) : letto;
                using var lettore = new StreamReader(flusso, Encoding.UTF8);
                var righe = (avanzo + lettore.ReadToEnd()).Split('\n');
                letto = flusso.Position;
                // L'ultima può essere ancora a metà: si completa la prossima volta
                avanzo = righe[^1];
                foreach (var riga in righe.SkipLast(1))
                {
                    Capisci(riga);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Senza il diario restano le schede sul disco
            }
        }
    }

    private void Capisci(string riga)
    {
        if (riga.Contains("] Client version: ", StringComparison.Ordinal))
        {
            // Steam si è appena aperto: quello che c'è prima parla di un'altra volta
            Scorda();
        }
        else if (CambiaStato().Match(riga) is { Success: true } trovato && int.TryParse(trovato.Groups[2].ValueSpan, CultureInfo.InvariantCulture, out var id))
        {
            var somma = trovato.Groups[3].Value.Split(',', StringSplitOptions.TrimEntries).Aggregate(0L, (s, nome) => s | Nomi.GetValueOrDefault(nome));
            // «Rimandato di tot secondi», a contare dall'ora della riga
            var quando = long.TryParse(trovato.Groups[4].ValueSpan, CultureInfo.InvariantCulture, out var fra) &&
                DateTime.TryParseExact(trovato.Groups[1].ValueSpan, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var ora)
                ? new DateTimeOffset(ora).ToUnixTimeSeconds() + fra : 0;
            if (somma != 0 && stati.GetValueOrDefault(id) != (somma, quando))
            {
                stati[id] = (somma, quando);
                Passi++;
            }
        }
    }

    private void Scorda()
    {
        if (stati.Count > 0)
        {
            stati.Clear();
            Passi++;
        }
    }

    // [2026-12-30 18:23:16] AppID 4020 state changed : Update Required,Update Queued,Update Running,Update Started, (Suspended)
    // [2026-12-30 18:23:16] AppID 107100 state changed : Update Required,Fully Installed, (Update delayed for 364250 secs)
    [GeneratedRegex(@"^\[([\d :-]+)\] AppID (\d+) state changed : ([^(]*)(?:\(Update delayed for (\d+) secs\))?")]
    private static partial Regex CambiaStato();
}
