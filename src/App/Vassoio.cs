using GamingCenter.Motore;
using static GamingCenter.Motore.Lingua;

namespace GamingCenter.App;

/// <summary>L'icona vicino all'orologio: riporta la finestra, fa partire uno degli ultimi giochi, o spegne tutto.</summary>
internal sealed class Vassoio : IDisposable
{
    private const string Nome = "Gaming Center";
    private const int Giochi = 5;

    private readonly Centro centro;
    private readonly Action<string> apri;
    private readonly Action spegni;
    private readonly ContextMenuStrip menu;
    private readonly NotifyIcon icona;
    private Action alClic = () => { };

    /// <summary>Apri riceve la pagina da mostrare, vuota se va bene quella che c'è.</summary>
    public Vassoio(Centro centro, Icon disegno, Action<string> apri, Action spegni)
    {
        (this.centro, this.apri, this.spegni) = (centro, apri, spegni);
        menu = new ContextMenuStrip { Renderer = new Notte(), ShowImageMargin = false, Font = new Font("Segoe UI", 9.75f), Padding = new Padding(4, 6, 4, 6) };
        menu.HandleCreated += (_, _) =>
        {
            var tondi = 2;
            _ = Win32.DwmSetWindowAttribute(menu.Handle, Win32.DWMWA_WINDOW_CORNER_PREFERENCE, ref tondi, sizeof(int));
        };
        menu.Opening += (_, e) =>
        {
            Riempi();
            // Un menu vuoto si annulla da solo, e fino a un attimo fa lo era
            e.Cancel = false;
        };
        icona = new NotifyIcon { Icon = disegno, Text = Nome, ContextMenuStrip = menu, Visible = true };
        icona.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                apri("");
            }
        };
        icona.BalloonTipClicked += (_, _) => alClic();
    }

    /// <summary>Un fumetto, per quando le notifiche non ci sono.</summary>
    public void Fumetto(Avviso avviso, Action clic)
    {
        alClic = clic;
        icona.ShowBalloonTip(5000, Corto(avviso.Titolo, 63), Corto(avviso.Testo, 255), ToolTipIcon.None);
    }

    /// <summary>Passandoci sopra si legge a che punto è l'installazione.</summary>
    public void Racconta(Lavoro lavoro)
    {
        var cosa = lavoro.Cosa switch
        {
            Cosa.Installa => Dico($"installo {lavoro.Nome}"),
            Cosa.Aggiorna => Dico($"aggiorno {lavoro.Nome}"),
            _ => Dico($"disinstallo {lavoro.Nome}"),
        };
        var quanto = lavoro is { Fase: Fase.Scarico, Tutti: > 0 } ? $", {100 * lavoro.Fatti / lavoro.Tutti}%" : "";
        var testo = lavoro.InCorso ? $"{Nome}: {cosa}{quanto}" : Nome;
        if (icona.Text != testo)
        {
            icona.Text = Corto(testo, 127);
        }
    }

    public void Dispose()
    {
        icona.Visible = false;
        icona.Dispose();
        menu.Dispose();
    }

    private void Riempi()
    {
        foreach (var vecchia in menu.Items.Cast<ToolStripItem>().ToList())
        {
            vecchia.Dispose();
        }
        menu.Items.Clear();
        Voce(Dico("Apri Gaming Center"), () => apri("")).Font = new Font(menu.Font, FontStyle.Bold);
        var giochi = centro.Giochi.Recenti.Take(Giochi).ToList();
        if (giochi.Count > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            foreach (var gioco in giochi)
            {
                Voce(gioco.Acceso ? Dico($"{gioco.Nome} è aperto") : Dico($"Gioca a {gioco.Nome}"), () => Gioca(gioco)).Enabled = !gioco.Acceso;
            }
        }
        var nuovi = centro.Programmi.Elenco().Count(p => p.Presenza == Presenza.DaAggiornare);
        if (nuovi > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            Voce(nuovi == 1 ? Dico("C'è un aggiornamento") : Dico($"Ci sono {nuovi} aggiornamenti"), () => apri("aggiornamenti"));
        }
        menu.Items.Add(new ToolStripSeparator());
        Voce(Dico("Chiudi tutto"), spegni);
    }

    private ToolStripMenuItem Voce(string testo, Action fai)
    {
        // Una & da sola in un menu diventa una sottolineatura
        var voce = new ToolStripMenuItem(testo.Replace("&", "&&", StringComparison.Ordinal), null, (_, _) => fai()) { Padding = new Padding(2, 4, 2, 4) };
        menu.Items.Add(voce);
        return voce;
    }

    private void Gioca(Gioco gioco)
    {
        try
        {
            centro.Giochi.Avvia(gioco.Id);
        }
        catch (Problema p)
        {
            Fumetto(new Avviso(Dico($"{gioco.Nome} non parte"), p.Testo, ""), () => apri(""));
        }
    }

    private static string Corto(string testo, int massimo) => testo.Length <= massimo ? testo : testo[..(massimo - 1)] + "…";

    /// <summary>Gli stessi colori della finestra.</summary>
    private sealed class Notte : ToolStripProfessionalRenderer
    {
        private static readonly Color Piano = Color.FromArgb(0x1d, 0x23, 0x45);
        private static readonly Color Scelta = Color.FromArgb(0x3a, 0x44, 0x74);
        private static readonly Color Testo = Color.FromArgb(0xee, 0xf0, 0xfb);
        private static readonly Color TestoBasso = Color.FromArgb(0x8b, 0x93, 0xb7);

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Piano);

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item is { Selected: true, Enabled: true })
            {
                using var pennello = new SolidBrush(Scelta);
                e.Graphics.FillRectangle(pennello, new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height));
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var penna = new Pen(Scelta);
            e.Graphics.DrawLine(penna, 10, e.Item.Height / 2, e.Item.Width - 10, e.Item.Height / 2);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            // Con Enabled a falso Windows disegnerebbe il testo grigio su grigio
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, e.Item.Enabled ? Testo : TestoBasso, e.TextFormat);
        }
    }
}
