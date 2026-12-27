using System.Collections.Concurrent;

namespace GamingCenter.Motore;

public sealed record Figura(byte[] Dati, string Tipo);

/// <summary>
/// Le immagini che la finestra chiede con un indirizzo di casa: /steam/730/copertina, /programma/discord e /cattura/CHIAVE/piccola.
/// Fuori da questi non risponde, quindi dalla finestra non si può leggere un file qualsiasi.
/// </summary>
public sealed class Figure(Giochi giochi, Programmi programmi, Catture catture, Catalogo catalogo, ISistema sistema, HttpClient rete, string cartella)
{
    private const int Miniatura = 640;
    private static readonly TimeSpan Durata = TimeSpan.FromDays(30);

    // Uno screenshot in 4K pesa: se la pagina ne chiede cento insieme si fanno in fila, o il PC si ferma
    private readonly SemaphoreSlim pochi = new(4);
    private readonly ConcurrentDictionary<string, Figura> icone = new();
    private readonly ConcurrentDictionary<string, Task<Figura?>> loghi = new();

    public async Task<Figura?> Trova(string percorso)
    {
        var pezzi = percorso.Trim('/').Split('/');
        return pezzi switch
        {
            ["steam", var numero, var quale] when int.TryParse(numero, out var id) && Enum.TryParse<Immagine>(quale, true, out var tipo) => DiSteam(id, tipo),
            ["programma", var id] when catalogo.Trova(id) is { } programma => Vera(programma) ?? await Logo(programma),
            ["cattura", var chiave, "piccola"] when catture.File(chiave) is { } file => await InPiccolo(file, chiave),
            ["cattura", var chiave, "grande"] when catture.File(chiave) is { } file => await Intera(file),
            _ => null,
        };
    }

    private Figura? DiSteam(int id, Immagine quale)
    {
        var steam = giochi.Steam;
        return steam?.Trova(quale, id, steam.Chi(sistema.AccountSteam)) is { } file ? DaFile(file) : null;
    }

    /// <summary>Se il programma è installato, la sua icona di Windows.</summary>
    private Figura? Vera(Programma programma)
    {
        if (programmi.NelMenu(programma) is not { } voce)
        {
            return null;
        }
        if (icone.TryGetValue(voce.Id, out var gia))
        {
            return gia;
        }
        return sistema.Icona(voce) is { } dati ? icone[voce.Id] = new Figura(dati, "image/png") : null;
    }

    private async Task<Figura?> Logo(Programma programma)
    {
        if (programma.Logo is null)
        {
            return null;
        }
        var arrivo = loghi.GetOrAdd(programma.Id, _ => Scarica(programma));
        var logo = await arrivo;
        if (logo is null)
        {
            // Senza rete non è detta l'ultima parola: la prossima volta si riprova
            loghi.TryRemove(programma.Id, out _);
        }
        return logo;
    }

    private async Task<Figura?> Scarica(Programma programma)
    {
        var file = Path.Combine(cartella, "loghi", programma.Id);
        var pronto = DaFile(file);
        if (pronto is not null && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < Durata)
        {
            return pronto;
        }
        try
        {
            var dati = await rete.GetByteArrayAsync(programma.Logo);
            if (Tipo(dati) is not { } tipo)
            {
                return pronto;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllBytesAsync(file, dati);
            return new Figura(dati, tipo);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            return pronto;
        }
    }

    /// <summary>Le miniature Windows se le tiene da sé. Quelle in HDR le facciamo noi, ci vuole tempo, e si mettono da parte.</summary>
    private async Task<Figura?> InPiccolo(string file, string chiave)
    {
        var parte = Hdr(file) ? Path.Combine(cartella, "miniature", chiave + ".jpg") : null;
        if (parte is not null && DaFile(parte) is { } pronta)
        {
            return pronta;
        }
        if (await InFila(() => sistema.Miniatura(file, Miniatura)) is not { } dati)
        {
            return parte is null ? DaFile(file) : null;
        }
        if (parte is not null)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(parte)!);
                await File.WriteAllBytesAsync(parte, dati);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // La prossima volta si rifà
            }
        }
        return new Figura(dati, "image/jpeg");
    }

    private async Task<Figura?> Intera(string file) =>
        !Hdr(file) ? DaFile(file) : await InFila(() => sistema.Traduci(file)) is { } dati ? new Figura(dati, "image/jpeg") : null;

    private static bool Hdr(string file) => Path.GetExtension(file).Equals(Catture.Hdr, StringComparison.OrdinalIgnoreCase);

    private async Task<byte[]?> InFila(Func<byte[]?> cosa)
    {
        await pochi.WaitAsync();
        try
        {
            return cosa();
        }
        finally
        {
            pochi.Release();
        }
    }

    private static Figura? DaFile(string file)
    {
        try
        {
            var dati = File.ReadAllBytes(file);
            return Tipo(dati) is { } tipo ? new Figura(dati, tipo) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Si guarda dentro il file, non il nome: passano solo immagini vere.</summary>
    public static string? Tipo(ReadOnlySpan<byte> dati) => dati switch
    {
        [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x00, 0x00, 0x01, 0x00, ..] => "image/x-icon",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "image/webp",
        [_, _, _, _, 0x66, 0x74, 0x79, 0x70, 0x61, 0x76, 0x69, 0x66 or 0x73, ..] => "image/avif",
        [0x42, 0x4D, ..] => "image/bmp",
        _ => null,
    };
}
