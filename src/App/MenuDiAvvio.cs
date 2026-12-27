using System.Drawing.Imaging;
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
    private const int SoloIcona = 0x4;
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

    public static byte[]? Icona(string id)
    {
        var tipo = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName($"shell:AppsFolder\\{id}", 0, ref tipo, out var voce) != 0)
        {
            return null;
        }
        var immagine = (nint)0;
        try
        {
            return ((IShellItemImageFactory)voce).GetImage(new Misura { Larga = Lato, Alta = Lato }, SoloIcona, out immagine) == 0 ? Png(immagine) : null;
        }
        finally
        {
            if (immagine != 0)
            {
                DeleteObject(immagine);
            }
            Marshal.ReleaseComObject(voce);
        }
    }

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

    /// <summary>Copia i punti uno per uno: Image.FromHbitmap perderebbe la trasparenza.</summary>
    private static byte[]? Png(nint immagine)
    {
        var testa = new TestaImmagine { Misura = Marshal.SizeOf<TestaImmagine>(), Piani = 1 };
        var schermo = GetDC(0);
        try
        {
            if (GetDIBits(schermo, immagine, 0, 0, null, ref testa, 0) == 0 || testa.Larga <= 0 || testa.Alta == 0)
            {
                return null;
            }
            var (larga, alta) = (testa.Larga, Math.Abs(testa.Alta));
            // Altezza negativa: le righe dall'alto in basso
            testa = new TestaImmagine { Misura = Marshal.SizeOf<TestaImmagine>(), Piani = 1, Bit = 32, Larga = larga, Alta = -alta };
            var punti = new byte[larga * alta * 4];
            if (GetDIBits(schermo, immagine, 0, (uint)alta, punti, ref testa, 0) == 0)
            {
                return null;
            }
            using var disegno = new Bitmap(larga, alta, PixelFormat.Format32bppPArgb);
            var blocco = disegno.LockBits(new Rectangle(0, 0, larga, alta), ImageLockMode.WriteOnly, disegno.PixelFormat);
            Marshal.Copy(punti, 0, blocco.Scan0, punti.Length);
            disegno.UnlockBits(blocco);
            using var uscita = new MemoryStream();
            disegno.Save(uscita, ImageFormat.Png);
            return uscita.ToArray();
        }
        finally
        {
            _ = ReleaseDC(0, schermo);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Misura
    {
        public int Larga, Alta;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TestaImmagine
    {
        public int Misura, Larga, Alta;
        public short Piani, Bit;
        public int Compressione, Peso, PuntiX, PuntiY, Colori, Importanti;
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

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(Misura misura, int come, out nint immagine);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string nome, nint contesto, ref Guid tipo, [MarshalAs(UnmanagedType.IUnknown)] out object voce);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(nint schermo, nint immagine, uint da, uint quante, byte[]? punti, ref TestaImmagine testa, uint come);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint cosa);

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint finestra);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint finestra, nint schermo);
}
