using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GamingCenter.Motore;

/// <summary>Dove il Gaming Center tiene le sue cose, e come le scrive.</summary>
public static class Dati
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static T? Leggi<T>(string file) where T : class
    {
        try
        {
            using var flusso = File.OpenRead(file);
            return JsonSerializer.Deserialize<T>(flusso, Json);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Scrive di fianco e poi scambia: se manca la corrente resta il file di prima. Falso se il disco non ne vuole sapere.</summary>
    public static bool Scrivi<T>(string file, T cosa)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var nuovo = $"{file}.{Guid.NewGuid():N}.tmp";
            using (var flusso = File.Create(nuovo))
            {
                JsonSerializer.Serialize(flusso, cosa, Json);
            }
            File.Move(nuovo, file, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

/// <summary>Un errore già scritto in parole semplici, da mostrare così com'è.</summary>
public sealed class Problema(string testo, Exception? causa = null) : Exception(testo, causa);
