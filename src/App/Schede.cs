using System.Runtime.InteropServices;

namespace GamingCenter.App;

/// <summary>
/// Le schede video come le vedono i giochi, da DXGI. In un portatile lo schermo è attaccato a quella del processore, e la scheda per
/// giocare non ha schermi suoi: chi guarda solo gli schermi non la trova.
/// </summary>
internal static partial class Schede
{
    private const uint Finta = 2;

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Descrizione
    {
        public fixed char Nome[128];
        public uint Marca, Modello, Sottomodello, Revisione;
        public nuint Memoria, MemoriaDiSistema, MemoriaCondivisa;
        public long Id;
        public uint Modi;
    }

    /// <summary>Quella con più memoria sua. Null se il PC ha solo la grafica di emergenza di Windows.</summary>
    public static unsafe string? PerGiocare()
    {
        if (CreateDXGIFactory1(new Guid("770aae78-f26f-4dba-a829-253c83d1b387"), out var fabbrica) < 0)
        {
            return null;
        }
        var (meglio, memoria) = ((string?)null, (nuint)0);
        try
        {
            for (uint i = 0; ; i++)
            {
                // Le due funzioni si chiamano per posto: EnumAdapters1 è la dodicesima di IDXGIFactory1, GetDesc1 la decima di IDXGIAdapter1
                nint scheda;
                if (((delegate* unmanaged<nint, uint, nint*, int>)(*(void***)fabbrica)[12])(fabbrica, i, &scheda) < 0)
                {
                    return meglio;
                }
                Descrizione d;
                var bene = ((delegate* unmanaged<nint, Descrizione*, int>)(*(void***)scheda)[10])(scheda, &d) >= 0;
                Marshal.Release(scheda);
                if (bene && (d.Modi & Finta) == 0 && (meglio is null || d.Memoria > memoria))
                {
                    (meglio, memoria) = (new string(d.Nome), d.Memoria);
                }
            }
        }
        finally
        {
            Marshal.Release(fabbrica);
        }
    }

    [LibraryImport("dxgi.dll")]
    private static partial int CreateDXGIFactory1(in Guid tipo, out nint fabbrica);
}
