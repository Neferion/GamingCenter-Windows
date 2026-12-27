using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using GamingCenter.Motore;

namespace GamingCenter.App;

/// <summary>Le figure che si chiedono a Windows: icone dei programmi, miniature degli screenshot, e gli screenshot in HDR tradotti per la pagina.</summary>
internal static class Immagini
{
    private const int SoloIcona = 0x4;
    private const int SoloMiniatura = 0x8;

    /// <summary>L'icona di una voce del menu Start, in PNG con la sua trasparenza.</summary>
    public static byte[]? Icona(string nome, int lato) => DallaShell(nome, lato, SoloIcona, PixelFormat.Format32bppPArgb, d => Salva(d, ImageFormat.Png));

    /// <summary>Le miniature di Esplora file: le fa lui, e se le ricorda. Quelle in HDR però le fa troppo chiare, e si fanno qui.</summary>
    public static byte[]? Miniatura(string file, int larga) => file.EndsWith(Catture.Hdr, StringComparison.OrdinalIgnoreCase)
        ? DaHdr(file, larga)
        : DallaShell(file, larga, SoloMiniatura, PixelFormat.Format32bppRgb, Jpeg);

    /// <summary>
    /// Uno screenshot in HDR ha numeri con la virgola: 1 sono 80 candele, e il bianco di un gioco di solito sta sulle 203. Si riporta quel
    /// bianco al bianco dello schermo, e quello che è ancora più luminoso si stringe piano nello spazio che resta, senza bruciarlo.
    /// Larga a 0 vuol dire grandezza piena.
    /// </summary>
    public static unsafe byte[]? DaHdr(string file, int larga)
    {
        const float bianco = 203f / 80f;
        const float ginocchio = 0.7f;
        var tenuti = new Stack<object>();
        T Tieni<T>(T cosa) where T : class
        {
            tenuti.Push(cosa);
            return cosa;
        }
        float* punti = null;
        try
        {
            var fabbrica = Tieni((IWICImagingFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a"))!)!);
            fabbrica.CreateDecoderFromFilename(file, 0, unchecked((int)0x80000000), 0, out var lettore);
            Tieni(lettore).GetFrame(0, out var foto);
            Tieni(foto).GetSize(out var l, out var a);
            foto.GetPixelFormat(out var forma);
            if (larga > 0 && larga < l)
            {
                fabbrica.CreateBitmapScaler(out var stringe);
                (l, a) = ((uint)larga, Math.Max(1, (uint)Math.Round((double)a * larga / l)));
                Tieni(stringe).Initialize(foto, l, a, 3);
                foto = stringe;
            }
            var virgola = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc919");
            fabbrica.CreateFormatConverter(out var traduce);
            Tieni(traduce).Initialize(foto, ref virgola, 0, 0, 0, 0);
            var (larghi, alti) = ((int)l, (int)a);
            punti = (float*)NativeMemory.Alloc((nuint)larghi * (nuint)alti, 16);
            traduce.CopyPixels(0, l * 16, l * a * 16, (nint)punti);

            var hdr = forma.ToByteArray()[15] is not (0x0c or 0x0e or 0x0f or 0x10);
            var base_ = hdr ? bianco : 1f;
            var picco = hdr ? Picco(punti, (long)larghi * alti) / base_ : 1f;
            var largo = (picco - ginocchio) / (1 - ginocchio);
            var sorgente = (nint)punti;
            using var disegno = new Bitmap(larghi, alti, PixelFormat.Format24bppRgb);
            var blocco = disegno.LockBits(new Rectangle(0, 0, larghi, alti), ImageLockMode.WriteOnly, disegno.PixelFormat);
            Parallel.For(0, alti, y =>
            {
                var da = (float*)sorgente + ((long)y * larghi * 4);
                var verso = (byte*)blocco.Scan0 + ((long)y * blocco.Stride);
                for (var x = 0; x < larghi; x++, da += 4, verso += 3)
                {
                    var massimo = MathF.Max(da[0], MathF.Max(da[1], da[2])) / base_;
                    var scala = 1 / base_;
                    if (picco > 1 && massimo > ginocchio)
                    {
                        var u = (massimo - ginocchio) / (1 - ginocchio);
                        scala *= (ginocchio + (1 - ginocchio) * MathF.Min(1, u * (1 + u / (largo * largo)) / (1 + u))) / massimo;
                    }
                    verso[0] = Gamma(da[2] * scala);
                    verso[1] = Gamma(da[1] * scala);
                    verso[2] = Gamma(da[0] * scala);
                }
            });
            disegno.UnlockBits(blocco);
            return Jpeg(disegno);
        }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException or ArgumentException or InvalidCastException)
        {
            return null;
        }
        finally
        {
            NativeMemory.Free(punti);
            while (tenuti.TryPop(out var cosa))
            {
                Marshal.ReleaseComObject(cosa);
            }
        }
    }

    // --- Dentro ---

    private static readonly byte[] Curva = [.. Enumerable.Range(0, 4097).Select(i => i / 4096.0).Select(v => (byte)Math.Round(255 * (v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055)))];

    private static byte Gamma(float luce) => Curva[luce > 0 ? luce < 1 ? (int)(luce * 4096 + 0.5f) : 4096 : 0];

    /// <summary>La luce più forte, senza contare quei pochi punti che stanno molto sopra a tutti gli altri.</summary>
    private static unsafe float Picco(float* punti, long quanti)
    {
        const int gradini = 2048;
        const float massima = 125;
        var conta = new long[gradini + 1];
        var passo = Math.Max(1, quanti / 400_000);
        long visti = 0;
        for (long i = 0; i < quanti; i += passo, visti++)
        {
            var luce = MathF.Max(punti[i * 4], MathF.Max(punti[i * 4 + 1], punti[i * 4 + 2]));
            conta[luce > 0 ? (int)(MathF.Sqrt(MathF.Min(luce, massima) / massima) * gradini) : 0]++;
        }
        var resto = visti / 2000;
        var qui = gradini;
        while (qui > 0 && (resto -= conta[qui]) >= 0)
        {
            qui--;
        }
        var radice = (float)(qui + 1) / gradini;
        return radice * radice * massima;
    }

    private static byte[]? DallaShell(string nome, int lato, int come, PixelFormat forma, Func<Bitmap, byte[]> salva)
    {
        var tipo = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(nome, 0, ref tipo, out var voce) != 0)
        {
            return null;
        }
        var immagine = (nint)0;
        try
        {
            return ((IShellItemImageFactory)voce).GetImage(new Misura { Larga = lato, Alta = lato }, come, out immagine) == 0 ? Copia(immagine, forma, salva) : null;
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

    /// <summary>Copia i punti uno per uno: Image.FromHbitmap perderebbe la trasparenza.</summary>
    private static byte[]? Copia(nint immagine, PixelFormat forma, Func<Bitmap, byte[]> salva)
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
            using var disegno = new Bitmap(larga, alta, forma);
            var blocco = disegno.LockBits(new Rectangle(0, 0, larga, alta), ImageLockMode.WriteOnly, forma);
            Marshal.Copy(punti, 0, blocco.Scan0, punti.Length);
            disegno.UnlockBits(blocco);
            return salva(disegno);
        }
        finally
        {
            _ = ReleaseDC(0, schermo);
        }
    }

    private static byte[] Salva(Bitmap disegno, ImageFormat forma)
    {
        using var uscita = new MemoryStream();
        disegno.Save(uscita, forma);
        return uscita.ToArray();
    }

    private static byte[] Jpeg(Bitmap disegno)
    {
        using var uscita = new MemoryStream();
        using var come = new EncoderParameters(1) { Param = { [0] = new EncoderParameter(Encoder.Quality, 90L) } };
        disegno.Save(uscita, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), come);
        return uscita.ToArray();
    }

    // --- Come le dichiara Windows. Delle interfacce lunghe c'è solo quello che serve: gli altri posti sono segnati e basta ---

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

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(Misura misura, int come, out nint immagine);
    }

    [ComImport, Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICImagingFactory
    {
        void CreateDecoderFromFilename([MarshalAs(UnmanagedType.LPWStr)] string file, nint chi, int permesso, int come, out IWICBitmapDecoder lettore);
        void P1();
        void P2();
        void P3();
        void P4();
        void P5();
        void P6();
        void CreateFormatConverter(out IWICFormatConverter traduce);
        void CreateBitmapScaler(out IWICBitmapScaler stringe);
    }

    [ComImport, Guid("9edde9e7-8dee-47ea-99df-e6faf2ed44bf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapDecoder
    {
        void P1();
        void P2();
        void P3();
        void P4();
        void P5();
        void P6();
        void P7();
        void P8();
        void P9();
        void P10();
        void GetFrame(int quale, out IWICBitmapSource foto);
    }

    [ComImport, Guid("00000120-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapSource
    {
        void GetSize(out uint larga, out uint alta);
        void GetPixelFormat(out Guid forma);
        void P1();
        void P2();
        void CopyPixels(nint quali, uint riga, uint tutti, nint verso);
    }

    [ComImport, Guid("00000302-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapScaler : IWICBitmapSource
    {
        new void GetSize(out uint larga, out uint alta);
        new void GetPixelFormat(out Guid forma);
        new void P1();
        new void P2();
        new void CopyPixels(nint quali, uint riga, uint tutti, nint verso);
        void Initialize(IWICBitmapSource da, uint larga, uint alta, int come);
    }

    [ComImport, Guid("00000301-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICFormatConverter : IWICBitmapSource
    {
        new void GetSize(out uint larga, out uint alta);
        new void GetPixelFormat(out Guid forma);
        new void P1();
        new void P2();
        new void CopyPixels(nint quali, uint riga, uint tutti, nint verso);
        void Initialize(IWICBitmapSource da, ref Guid forma, int punteggiatura, nint colori, double soglia, int tavola);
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
