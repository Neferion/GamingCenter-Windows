using System.Reflection;
using System.Runtime.InteropServices;
using GamingCenter.Motore;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GamingCenter.App;

/// <summary>
/// La finestra: niente barra del titolo di Windows, e dentro il motore di Edge che mostra le pagine della cartella web.
/// Le pagine stanno nel programma, non su un sito: gli indirizzi di Casa ricevono risposta da qui e basta.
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
    private CoreWebView2Environment? ambiente;
    private bool ridottaDaNoi;
    private bool eraGrande;
    private bool pronta;

    public Finestra(Diario diario)
    {
        this.diario = diario;
        centro = new Centro(Program.Cartella, new SistemaWindows(), new PacchettiWinget(diario));
        Text = "Gaming Center";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        BackColor = Notte;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = false;
        Controls.Add(vista);
        centro.Manda += messaggio => NellaFinestra(() => vista.CoreWebView2?.PostWebMessageAsJson(messaggio));
        centro.PerLaFinestra += cosa => NellaFinestra(() => Fai(cosa));
        centro.Giochi.Acceso += id => NellaFinestra(() => GiocoAcceso(id));
    }

    /// <summary>Riporta la finestra davanti alle altre. Si può chiamare da qualunque thread.</summary>
    public void VieniAvanti() => NellaFinestra(() =>
    {
        if (WindowState == FormWindowState.Minimized)
        {
            Win32.ShowWindow(Handle, Win32.SW_RESTORE);
        }
        Activate();
    });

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
            MessageBox.Show(this, $"Il Gaming Center non riesce ad aprirsi.\n\n{errore.Message}\n\nI dettagli sono in {diario.File}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (pronta)
        {
            _ = Task.Run(centro.Programmi.Riguarda);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (!pronta)
        {
            return;
        }
        var ridotta = WindowState == FormWindowState.Minimized;
        // Da ridotta non disegna, non riproduce trailer e guarda il disco più di rado: i giochi hanno bisogno del PC più di noi
        vista.Visible = !ridotta;
        centro.Giochi.Riposo = ridotta;
        vista.CoreWebView2.MemoryUsageTargetLevel = ridotta ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
        if (!ridotta)
        {
            ridottaDaNoi = false;
            centro.Avvisa("finestra", new { massimizzata = WindowState == FormWindowState.Maximized });
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && centro.Programmi.Lavori().Any(l => l.InCorso) &&
            MessageBox.Show(this, "C'è un'installazione in corso. Se chiudi adesso si ferma a metà.\n\nChiudere lo stesso?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        Posto.Ricorda(this);
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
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
        base.WndProc(ref m);
    }

    private async Task Prepara()
    {
        // GC_EDGE serve alle prove, per collegarsi alla pagina da fuori
        var opzioni = new CoreWebView2EnvironmentOptions($"--autoplay-policy=no-user-gesture-required {Environment.GetEnvironmentVariable("GC_EDGE")}".Trim(), "it-IT");
        ambiente = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.Cartella, "edge"), opzioni);
        await vista.EnsureCoreWebView2Async(ambiente);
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
                web.Reload();
            }
        };
        pronta = true;
        web.Navigate($"{Casa}index.html");
        centro.Comincia();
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
        switch (cosa)
        {
            case "riduci":
                WindowState = FormWindowState.Minimized;
                break;
            case "ingrandisci":
                WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                break;
            case "chiudi":
                Close();
                break;
        }
    }

    private void GiocoAcceso(int id)
    {
        if (id != 0 && centro.Scelte.Riduci && WindowState != FormWindowState.Minimized)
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
        var scarica = new TaskDialogCommandLinkButton("Scarica WebView2", "Si apre la pagina di Microsoft. Installalo e riapri il Gaming Center.");
        var chiudi = new TaskDialogCommandLinkButton("Chiudi");
        var scelta = TaskDialog.ShowDialog(this, new TaskDialogPage
        {
            Caption = Text,
            Heading = "Manca un pezzo di Windows",
            Text = "Il Gaming Center usa WebView2, il motore di Edge, che su questo PC non c'è.",
            Icon = TaskDialogIcon.Information,
            Buttons = { scarica, chiudi },
        });
        if (scelta == scarica)
        {
            new SistemaWindows().Apri("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
        }
        Close();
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
