using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using GamingCenter.Motore;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using static GamingCenter.Motore.Lingua;

namespace GamingCenter.App;

/// <summary>
/// La finestra: niente barra del titolo di Windows, e dentro il motore di Edge che mostra le pagine della cartella web.
/// Le pagine stanno nel programma, non su un sito: gli indirizzi di Casa ricevono risposta da qui e basta.
/// Quando si riduce o si chiude può restare in background: la finestra sparisce, e resta l'icona vicino all'orologio.
/// </summary>
internal sealed class Finestra : Form
{
    private const string Casa = "https://gamingcenter.example/";
    private static readonly Color Notte = Color.FromArgb(0x11, 0x17, 0x2f);

    /// <summary>Cosa può fare la pagina: prendere immagini e video solo da Steam, e nient'altro da nessuno.</summary>
    private const string Regole =
        "default-src 'none'; script-src 'self'; style-src 'self'; font-src 'self'; " +
        "img-src 'self' https://shared.akamai.steamstatic.com; " +
        "media-src 'self' blob: https://video.akamai.steamstatic.com; connect-src 'self' https://video.akamai.steamstatic.com; " +
        "base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    private static readonly Dictionary<string, string> Pagine = Assembly.GetExecutingAssembly().GetManifestResourceNames()
        .Where(n => n.StartsWith("web", StringComparison.Ordinal)).ToDictionary(n => n[4..].Replace('\\', '/'), StringComparer.Ordinal);

    private readonly WebView2 vista = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Notte };
    private readonly Diario diario;
    private readonly Centro centro;
    private readonly Velo velo;
    private CoreWebView2Environment? ambiente;
    private Vassoio? vassoio;
    private Notifiche? notifiche;
    private bool ridottaDaNoi;
    private bool eraGrande;
    private bool pronta;
    // La domanda aperta nella pagina: «riduci», «chiudi», o niente
    private string inDomanda = "";
    private bool spegne;

    public Finestra(Diario diario)
    {
        this.diario = diario;
        centro = new Centro(Program.Cartella, new SistemaWindows { Chiedi = ScegliCartella }, new PacchettiWinget(diario));
        Text = "Gaming Center";
        Icon = Disegno(32);
        BackColor = Notte;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = false;
        velo = new Velo(Disegno(Velo.Lato)) { Dock = DockStyle.Fill, BackColor = Notte };
        Controls.Add(velo);
        Controls.Add(vista);
        centro.Manda += messaggio => NellaFinestra(() => vista.CoreWebView2?.PostWebMessageAsJson(messaggio));
        centro.PerLaFinestra += cosa => NellaFinestra(() => Fai(cosa));
        centro.Giochi.Acceso += id => NellaFinestra(() => GiocoAcceso(id));
        centro.Programmi.Avanza += lavoro => NellaFinestra(() => vassoio?.Racconta(lavoro));
        centro.Avvisi.Arriva += avviso => NellaFinestra(() => Avvisa(avviso));
    }

    /// <summary>Riporta la finestra davanti alle altre. Si può chiamare da qualunque thread.</summary>
    public void VieniAvanti() => NellaFinestra(Avanti);

    /// <summary>È stata aperta una versione più nuova: questa le lascia il posto. Se sta installando qualcosa prima lo chiede.</summary>
    public void FaiPosto() => NellaFinestra(Spegni);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        var si = 1;
        var bordo = 0x005a332b;
        _ = Win32.DwmSetWindowAttribute(Handle, Win32.DWMWA_USE_IMMERSIVE_DARK_MODE, ref si, sizeof(int));
        _ = Win32.DwmSetWindowAttribute(Handle, Win32.DWMWA_BORDER_COLOR, ref bordo, sizeof(int));
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Posto.Leggi().Metti(this);
        try
        {
            await Prepara();
        }
        catch (WebView2RuntimeNotFoundException)
        {
            diario.Scrivi("finestra", "Manca WebView2");
            SenzaMotore();
        }
        catch (Exception errore)
        {
            diario.Scrivi("finestra", errore);
            MessageBox.Show(this, Dico($"Il Gaming Center non riesce ad aprirsi.\n\n{errore.Message}\n\nI dettagli sono in {diario.File}"), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (pronta)
        {
            _ = Task.Run(centro.Riguarda);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Riposa(WindowState == FormWindowState.Minimized);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
        {
            Riposa(WindowState == FormWindowState.Minimized);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Se Windows si sta spegnendo non si chiede niente a nessuno. TaskManagerClosing è una chiusura chiesta da un altro programma,
        // e può essere anche la barra delle applicazioni
        if (e.CloseReason is CloseReason.UserClosing or CloseReason.TaskManagerClosing && pronta && !spegne)
        {
            var lavora = InCorso().Count > 0;
            if (centro.Scelte.Chiudendo == Sparendo.Sfondo)
            {
                e.Cancel = true;
                Sparisci();
                return;
            }
            if (inDomanda != "chiudi" && (lavora || centro.Scelte.Chiudendo == Sparendo.Chiedi))
            {
                e.Cancel = true;
                Domanda("chiudi");
                return;
            }
            // Qui si arriva insistendo a domanda aperta: vuol dire sì, o che la pagina si è bloccata e non si vede
            if (lavora && MessageBox.Show(this, Dico("C'è un'installazione in corso. Se chiudi adesso si ferma a metà.\n\nVuoi chiudere lo stesso?"), Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }
        }
        Posto.Ricorda(this);
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            notifiche?.Dispose();
            vassoio?.Dispose();
            centro.Dispose();
            vista.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>
    /// Toglie la barra del titolo ma lascia il resto della cornice: così restano ombra, angoli tondi, bordi da trascinare
    /// e l'aggancio ai lati dello schermo.
    /// </summary>
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Win32.WM_NCCALCSIZE && m.WParam != 0)
        {
            var sopra = Marshal.PtrToStructure<Win32.Riquadro>(m.LParam).Sopra;
            base.WndProc(ref m);
            var riquadro = Marshal.PtrToStructure<Win32.Riquadro>(m.LParam);
            // Massimizzata, Windows la fa sporgere dallo schermo quanto la cornice. Lo si chiede a lui: WindowState qui è ancora quello di prima
            var dpi = (uint)DeviceDpi;
            riquadro.Sopra = sopra + (Win32.IsZoomed(Handle) ? Win32.GetSystemMetricsForDpi(Win32.SM_CYSIZEFRAME, dpi) + Win32.GetSystemMetricsForDpi(Win32.SM_CXPADDEDBORDER, dpi) : 0);
            Marshal.StructureToPtr(riquadro, m.LParam, false);
            m.Result = 0;
            return;
        }
        // Dalla barra delle applicazioni e da tastiera si riduce così, senza passare dal nostro pulsante
        if (m.Msg == Win32.WM_SYSCOMMAND && (m.WParam & 0xFFF0) == Win32.SC_MINIMIZE && pronta)
        {
            Riduci();
            return;
        }
        base.WndProc(ref m);
    }

    private async Task Prepara()
    {
        await AccendiEdge();
        var web = vista.CoreWebView2;
        var regole = web.Settings;
        regole.AreDefaultContextMenusEnabled = false;
        regole.AreBrowserAcceleratorKeysEnabled = false;
        regole.AreDevToolsEnabled = false;
        regole.IsStatusBarEnabled = false;
        regole.IsPasswordAutosaveEnabled = false;
        regole.IsGeneralAutofillEnabled = false;
        regole.IsSwipeNavigationEnabled = false;
        regole.IsBuiltInErrorPageEnabled = false;
        // Serve per trascinare la finestra dalla sua cima
        regole.IsNonClientRegionSupportEnabled = true;

        web.AddWebResourceRequestedFilter($"{Casa}*", CoreWebView2WebResourceContext.All);
        web.WebResourceRequested += Servi;
        web.WebMessageReceived += Ascolta;
        web.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        web.DownloadStarting += (_, e) => e.Cancel = true;
        web.NewWindowRequested += (_, e) => e.Handled = true;
        web.NavigationStarting += (_, e) => e.Cancel = !e.Uri.StartsWith(Casa, StringComparison.Ordinal);
        web.ProcessFailed += (_, e) =>
        {
            diario.Scrivi("finestra", $"Il motore di Edge si è fermato: {e.ProcessFailedKind}, {e.Reason}");
            if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.RenderProcessExited)
            {
                velo.Dispose();
                web.Reload();
            }
        };
        pronta = true;
        web.Navigate($"{Casa}index.html");
        centro.Comincia();
        vassoio = new Vassoio(centro, Disegno(16), Apri, Spegni);
        notifiche = new Notifiche(Text, Disegno(64), diario);
    }

    /// <summary>
    /// Edge non parte due volte nella stessa cartella con due lingue diverse. Chi cambia lingua, chiude e riapre subito può trovarci ancora
    /// quello di prima, che se ne va dopo qualche istante: lo si aspetta.
    /// </summary>
    private async Task AccendiEdge()
    {
        const int GiaApertoInAltroModo = unchecked((int)0x8007139F);
        // GC_EDGE serve alle prove, per collegarsi alla pagina da fuori
        var opzioni = new CoreWebView2EnvironmentOptions($"--autoplay-policy=no-user-gesture-required {Environment.GetEnvironmentVariable("GC_EDGE")}".Trim(), Modi.Name);
        for (var prova = 1; ; prova++)
        {
            try
            {
                ambiente = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.Cartella, "edge"), opzioni);
                await vista.EnsureCoreWebView2Async(ambiente);
                return;
            }
            catch (COMException e) when (e.HResult == GiaApertoInAltroModo && prova < 60)
            {
                await Task.Delay(250);
            }
        }
    }

    private async void Ascolta(object? chi, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!e.Source.StartsWith(Casa, StringComparison.Ordinal))
        {
            return;
        }
        var domanda = e.WebMessageAsJson;
        var risposta = await Task.Run(() => centro.Rispondi(domanda));
        if (!IsDisposed)
        {
            vista.CoreWebView2.PostWebMessageAsJson(risposta);
        }
    }

    private async void Servi(object? chi, CoreWebView2WebResourceRequestedEventArgs e)
    {
        using var rinvio = e.GetDeferral();
        var percorso = new Uri(e.Request.Uri).AbsolutePath.TrimStart('/');
        if (Pagine.TryGetValue(percorso, out var nome))
        {
            e.Response = Risposta(Assembly.GetExecutingAssembly().GetManifestResourceStream(nome), Tipo(percorso), "no-cache");
            return;
        }
        var figura = await Task.Run(() => centro.Figure.Trova(percorso));
        e.Response = figura is null ? Risposta(null, "", "") : Risposta(new MemoryStream(figura.Dati), figura.Tipo, "no-cache");
    }

    private CoreWebView2WebResourceResponse Risposta(Stream? dati, string tipo, string ricorda) => dati is null
        ? ambiente!.CreateWebResourceResponse(null, 404, "Not Found", "")
        : ambiente!.CreateWebResourceResponse(dati, 200, "OK",
            $"Content-Type: {tipo}\r\nCache-Control: {ricorda}\r\nContent-Security-Policy: {Regole}\r\nX-Content-Type-Options: nosniff");

    private static string Tipo(string file) => Path.GetExtension(file) switch
    {
        ".html" => "text/html; charset=utf-8",
        ".js" or ".mjs" => "text/javascript; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".svg" => "image/svg+xml",
        ".webp" => "image/webp",
        ".woff2" => "font/woff2",
        _ => "text/plain; charset=utf-8",
    };

    private void Fai(string cosa)
    {
        inDomanda = "";
        switch (cosa)
        {
            case "ingrandisci":
                WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                break;
            case "riduci":
                Riduci();
                break;
            case "chiudi":
                Close();
                break;
            case "pronta":
                velo.Dispose();
                break;
            // Le risposte alla domanda. Quella che manca è «resta»: non c'è niente da fare
            case "sfondo":
                Sparisci();
                break;
            case "barra":
                WindowState = FormWindowState.Minimized;
                break;
            case "spegni":
                spegne = true;
                Close();
                break;
        }
    }

    // --- Ridursi, sparire, tornare ---

    private void Avanti()
    {
        if (!Visible)
        {
            Show();
        }
        if (WindowState == FormWindowState.Minimized)
        {
            Win32.ShowWindow(Handle, Win32.SW_RESTORE);
        }
        Activate();
        if (ActiveForm != this)
        {
            // Windows non sempre lascia prendere il posto a chi è davanti, ma farsi vedere sì
            TopMost = true;
            TopMost = false;
        }
    }

    private void Apri(string pagina)
    {
        Avanti();
        if (pagina.Length > 0)
        {
            centro.Avvisa("vai", pagina);
        }
    }

    private void Riduci()
    {
        switch (centro.Scelte.Riducendo)
        {
            case Sparendo.Sfondo:
                Sparisci();
                break;
            case Sparendo.Normale:
                WindowState = FormWindowState.Minimized;
                break;
            // Chi insiste a domanda aperta ha già risposto
            case var _ when inDomanda == "riduci":
                WindowState = FormWindowState.Minimized;
                break;
            default:
                Domanda("riduci");
                break;
        }
    }

    /// <summary>La finestra va via anche dalla barra delle applicazioni, e resta l'icona vicino all'orologio. Tutto il resto continua.</summary>
    private void Sparisci()
    {
        Posto.Ricorda(this);
        ridottaDaNoi = false;
        // Prima la pagina e poi la finestra: a finestra già nascosta Edge non se ne accorge, e continua a far girare il trailer
        Riposa(true);
        Hide();
        if (centro.Presentati())
        {
            Avvisa(new Avviso(Dico("Resto qui, vicino all'orologio"), Dico("Clicca sulla mia icona e torno. Se non la vedi, è dietro la freccina ^."), ""));
        }
    }

    private void Avvisa(Avviso avviso)
    {
        void Clic() => NellaFinestra(() => Apri(avviso.Pagina));
        if (notifiche?.Manda(avviso, Clic) != true)
        {
            vassoio?.Fumetto(avviso, Clic);
        }
    }

    private void Spegni()
    {
        if (InCorso().Count > 0 && inDomanda != "chiudi")
        {
            Domanda("chiudi");
            return;
        }
        Fai("spegni");
    }

    /// <summary>La domanda la fa la pagina, con i suoi colori e anche per chi usa il controller. La risposta arriva a Fai.</summary>
    private void Domanda(string cosa)
    {
        inDomanda = cosa;
        Avanti();
        centro.Avvisa("domanda", new { cosa, lavori = InCorso().Select(l => l.Nome) });
    }

    private List<Lavoro> InCorso() => [.. centro.Programmi.Lavori().Where(l => l.InCorso)];

    /// <summary>Nascosta o ridotta non disegna, non riproduce trailer e guarda il disco più di rado: i giochi hanno bisogno del PC più di noi.</summary>
    private void Riposa(bool via)
    {
        if (!pronta || Disposing || IsDisposed)
        {
            return;
        }
        vista.Visible = !via;
        centro.Giochi.Riposo = via;
        centro.Avvisi.Nascosta = via;
        vista.CoreWebView2.MemoryUsageTargetLevel = via ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
        if (!via)
        {
            ridottaDaNoi = false;
            centro.Avvisa("finestra", new { massimizzata = WindowState == FormWindowState.Maximized });
        }
    }

    private string? ScegliCartella(string domanda) => Invoke(() =>
    {
        using var scelta = new FolderBrowserDialog { Description = domanda, UseDescriptionForTitle = true, ShowNewFolderButton = false };
        return scelta.ShowDialog(this) == DialogResult.OK ? scelta.SelectedPath : null;
    });

    /// <summary>L'icona del programma nella misura giusta per questo schermo: presa piccola e allargata, in 4K è sfocata.</summary>
    private Icon Disegno(int lato) => Icon.ExtractIcon(Environment.ProcessPath!, 0, lato * DeviceDpi / 96) ?? SystemIcons.Application;

    private void GiocoAcceso(int id)
    {
        if (id != 0 && centro.Scelte.Riduci && Visible && WindowState != FormWindowState.Minimized)
        {
            Posto.Ricorda(this);
            eraGrande = WindowState == FormWindowState.Maximized;
            WindowState = FormWindowState.Minimized;
            ridottaDaNoi = true;
        }
        else if (id == 0 && ridottaDaNoi)
        {
            // Torna senza rubare il posto a chi è davanti. Se era a tutto schermo non si può: così tornerebbe piccola
            Win32.ShowWindow(Handle, eraGrande ? Win32.SW_RESTORE : Win32.SW_SHOWNOACTIVATE);
        }
    }

    private void SenzaMotore()
    {
        var scarica = new TaskDialogCommandLinkButton(Dico("Scarica WebView2"), Dico("Si apre la pagina di Microsoft. Installalo e riapri il Gaming Center."));
        var chiudi = new TaskDialogCommandLinkButton(Dico("Chiudi"));
        var scelta = TaskDialog.ShowDialog(this, new TaskDialogPage
        {
            Caption = Text,
            Heading = Dico("Manca un pezzo di Windows"),
            Text = Dico("Il Gaming Center usa WebView2, il motore di Edge, che su questo PC non c'è."),
            Icon = TaskDialogIcon.Information,
            Buttons = { scarica, chiudi },
        });
        if (scelta == scarica)
        {
            new SistemaWindows().Apri("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
        }
        Close();
    }

    /// <summary>
    /// Il nostro segno, finché la pagina non è pronta. La prima volta Edge ci mette qualche secondo, e una finestra vuota sembra rotta.
    /// </summary>
    private sealed class Velo : Control
    {
        public const int Lato = 96;
        private readonly Bitmap segno;

        public Velo(Icon disegno)
        {
            using (disegno)
            {
                segno = disegno.ToBitmap();
            }
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            // La tastiera è della pagina, anche mentre sta qui sotto
            SetStyle(ControlStyles.Selectable, false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var lato = Lato * DeviceDpi / 96;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(segno, (Width - lato) / 2, (Height - lato) / 2, lato, lato);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                segno.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    private void NellaFinestra(Action cosa)
    {
        if (!IsHandleCreated || IsDisposed)
        {
            return;
        }
        try
        {
            BeginInvoke(cosa);
        }
        catch (InvalidOperationException)
        {
            // Si sta chiudendo
        }
    }

    /// <summary>Dove stava la finestra l'ultima volta.</summary>
    private sealed record Posto(int X, int Y, int Larga, int Alta, bool Massimizzata)
    {
        private static string File => Path.Combine(Program.Cartella, "finestra.json");

        public static Posto Leggi() => Dati.Leggi<Posto>(File) ?? new Posto(0, 0, 0, 0, false);

        public static void Ricorda(Form finestra)
        {
            if (finestra.WindowState == FormWindowState.Minimized)
            {
                return;
            }
            var qui = finestra.WindowState == FormWindowState.Normal ? finestra.Bounds : finestra.RestoreBounds;
            Dati.Scrivi(File, new Posto(qui.X, qui.Y, qui.Width, qui.Height, finestra.WindowState == FormWindowState.Maximized));
        }

        public void Metti(Form finestra)
        {
            var scala = finestra.DeviceDpi / 96.0;
            finestra.MinimumSize = new Size((int)(940 * scala), (int)(600 * scala));
            var qui = new Rectangle(X, Y, Larga, Alta);
            // Se lo schermo di allora non c'è più, o è la prima volta, si comincia al centro
            if (Larga > 0 && Screen.AllScreens.Any(s => Rectangle.Intersect(s.WorkingArea, qui) is { Width: > 200, Height: > 100 }))
            {
                finestra.Bounds = qui;
                // Se quello schermo ha un altro ingrandimento, Windows l'ha appena ridimensionata: si rimette com'era
                finestra.Bounds = qui;
            }
            else
            {
                var spazio = Screen.FromControl(finestra).WorkingArea;
                var larga = Math.Min((int)(1360 * scala), spazio.Width * 94 / 100);
                var alta = Math.Min((int)(860 * scala), spazio.Height * 94 / 100);
                finestra.Bounds = new Rectangle(spazio.X + (spazio.Width - larga) / 2, spazio.Y + (spazio.Height - alta) / 2, larga, alta);
            }
            if (Massimizzata)
            {
                finestra.WindowState = FormWindowState.Maximized;
            }
        }
    }
}
