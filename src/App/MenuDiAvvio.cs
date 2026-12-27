using System.Runtime.InteropServices;
using GamingCenter.Motore;

namespace GamingCenter.App;

/// <summary>
/// Il menu Start visto da dentro: shell:AppsFolder elenca tutto quello che si può aprire, programmi classici e app dello Store,
/// con la sua icona vera.
/// </summary>
internal static class MenuDiAvvio
{
    private const uint NomeSemplice = 0;
    private const uint NomePerAprire = 0x80018001;
    private const int Lato = 128;

    public static IReadOnlyList<VoceMenu> Voci()
    {
        var voci = new List<VoceMenu>();
        var tipo = typeof(IShellItem).GUID;
        if (SHCreateItemFromParsingName("shell:AppsFolder", 0, ref tipo, out var cartella) != 0)
        {
            return voci;
        }
        var elenca = new Guid("94f60519-2850-4924-aa5a-d15e84868039");
        var tipoElenco = typeof(IEnumShellItems).GUID;
        if (((IShellItem)cartella).BindToHandler(0, ref elenca, ref tipoElenco, out var trovato) != 0)
        {
            return voci;
        }
        var elenco = (IEnumShellItems)trovato;
        while (elenco.Next(1, out var voce, out var quante) == 0 && quante == 1)
        {
            if (Nome(voce, NomeSemplice) is { Length: > 0 } nome && Nome(voce, NomePerAprire) is { Length: > 0 } id)
            {
                voci.Add(new VoceMenu(nome, id));
            }
            Marshal.ReleaseComObject(voce);
        }
        Marshal.ReleaseComObject(elenco);
        Marshal.ReleaseComObject(cartella);
        return voci;
    }

    public static byte[]? Icona(string id) => Immagini.Icona($"shell:AppsFolder\\{id}", Lato);

    private static string? Nome(IShellItem voce, uint quale)
    {
        if (voce.GetDisplayName(quale, out var testo) != 0)
        {
            return null;
        }
        var nome = Marshal.PtrToStringUni(testo);
        Marshal.FreeCoTaskMem(testo);
        return nome;
    }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        [PreserveSig] int BindToHandler(nint contesto, ref Guid cosa, ref Guid tipo, [MarshalAs(UnmanagedType.IUnknown)] out object trovato);
        [PreserveSig] int GetParent(out IShellItem sopra);
        [PreserveSig] int GetDisplayName(uint quale, out nint nome);
        [PreserveSig] int GetAttributes(uint quali, out uint attributi);
        [PreserveSig] int Compare(IShellItem altra, uint come, out int ordine);
    }

    [ComImport, Guid("70629033-e363-4a28-a567-0db78006e6d7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumShellItems
    {
        [PreserveSig] int Next(uint quante, out IShellItem voce, out uint prese);
        [PreserveSig] int Skip(uint quante);
        [PreserveSig] int Reset();
        [PreserveSig] int Clone(out IEnumShellItems copia);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string nome, nint contesto, ref Guid tipo, [MarshalAs(UnmanagedType.IUnknown)] out object voce);
}
