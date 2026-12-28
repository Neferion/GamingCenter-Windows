using System.Text.Json;
using System.Text.Json.Nodes;

namespace GamingCenter.Motore;

/// <summary>
/// Se è uscita una versione nuova di questo programma. Lo dice GitHub, da dove lo si scarica. Qui non si scarica e non si installa niente:
/// si avvisa, e il resto lo fa la persona.
/// </summary>
public sealed class Proprio(HttpClient rete, Diario diario, string versione = Centro.Versione)
{
    public const string Pagina = "https://github.com/Neferion/GamingCenter-Windows";
    public const string Domanda = "https://api.github.com/repos/Neferion/GamingCenter-Windows/releases/latest";

    /// <summary>Come 1.1. Null se questa è l'ultima, o se non si sa.</summary>
    public string? Nuova { get; private set; }

    public event Action? Cambiata;

    public async Task Controlla(CancellationToken stop = default)
    {
        try
        {
            using var risposta = await rete.GetAsync(Domanda, stop);
            if (!risposta.IsSuccessStatusCode)
            {
                return;
            }
            var ultima = ((string?)JsonNode.Parse(await risposta.Content.ReadAsStringAsync(stop))?["tag_name"])?.TrimStart('v');
            var nuova = Version.TryParse(ultima, out var sua) && sua > Version.Parse(versione) ? ultima : null;
            if (nuova != Nuova)
            {
                Nuova = nuova;
                Cambiata?.Invoke();
            }
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException || (e is TaskCanceledException && !stop.IsCancellationRequested))
        {
            diario.Scrivi("gaming center", $"GitHub non dice qual è l'ultima versione: {e.Message}");
        }
    }
}
