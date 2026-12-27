using System.Globalization;

namespace GamingCenter.Motore;

/// <summary>Un file di testo con quello che succede, per capire cosa è andato storto. Non cresce oltre mezzo mega.</summary>
public sealed class Diario(string file)
{
    private const long Massimo = 512 * 1024;
    private readonly Lock chiave = new();

    public string File { get; } = file;

    public void Scrivi(string chi, Exception errore) =>
        Scrivi(chi, errore is Problema { InnerException: { } causa } ? $"{errore.Message} [{causa}]" : errore is Problema ? errore.Message : errore.ToString());

    public void Scrivi(string chi, string cosa)
    {
        lock (chiave)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(File)!);
                if (new FileInfo(File) is { Exists: true, Length: > Massimo })
                {
                    System.IO.File.Move(File, File + ".vecchio", overwrite: true);
                }
                System.IO.File.AppendAllText(File,
                    $"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}  {chi,-10} {cosa}{Environment.NewLine}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Se non si riesce a scrivere il diario, pazienza
            }
        }
    }
}
