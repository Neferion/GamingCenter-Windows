using System.Drawing.Imaging;
using GamingCenter.Motore;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace GamingCenter.App;

/// <summary>
/// Le notifiche di Windows. Quelle che arrivano mentre si gioca, o con «Non disturbare», restano nel centro notifiche per dopo:
/// i fumetti dell'icona vicino all'orologio invece si perdono.
/// </summary>
internal sealed class Notifiche : IDisposable
{
    /// <summary>Come ci chiama Windows. È scritto anche nell'installatore.</summary>
    public const string Id = "Neferion.GamingCenter";

    // Chi parte senza passare dall'installatore si presenta così: un nome e un'icona nel registro della persona
    private const string Chiave = @"Software\Classes\AppUserModelId\" + Id;

    private readonly Diario diario;
    private readonly ToastNotifier? notificatore;

    // Se nessuno le tiene, .NET le butta via e il clic non arriva più
    private readonly List<ToastNotification> mandate = [];

    public Notifiche(string nome, Icon disegno, Diario diario)
    {
        this.diario = diario;
        try
        {
            var figura = Path.Combine(Program.Cartella, "icona.png");
            using (var punti = disegno.ToBitmap())
            {
                punti.Save(figura, ImageFormat.Png);
            }
            using var chiave = Registry.CurrentUser.CreateSubKey(Chiave);
            chiave.SetValue("DisplayName", nome);
            chiave.SetValue("IconUri", figura);
            notificatore = ToastNotificationManager.CreateToastNotifier(Id);
        }
        catch (Exception e)
        {
            // Qualcuno le toglie da Windows: si resta con i fumetti
            diario.Scrivi("notifiche", e);
        }
    }

    /// <summary>Falso se Windows non le vuole. Clic arriva da un altro thread.</summary>
    public bool Manda(Avviso avviso, Action clic)
    {
        if (notificatore is null)
        {
            return false;
        }
        try
        {
            var testo = new XmlDocument();
            testo.LoadXml("<toast><visual><binding template='ToastGeneric'><text/><text/></binding></visual></toast>");
            var righe = testo.GetElementsByTagName("text");
            righe[0].InnerText = avviso.Titolo;
            righe[1].InnerText = avviso.Testo;
            var notifica = new ToastNotification(testo);
            notifica.Activated += (_, _) => clic();
            mandate.Add(notifica);
            notificatore.Show(notifica);
            return true;
        }
        catch (Exception e)
        {
            diario.Scrivi("notifiche", e);
            return false;
        }
    }

    /// <summary>A programma chiuso un clic non aprirebbe più niente: se ne vanno insieme.</summary>
    public void Dispose()
    {
        if (mandate.Count == 0)
        {
            return;
        }
        try
        {
            ToastNotificationManager.History.Clear(Id);
        }
        catch (Exception e)
        {
            diario.Scrivi("notifiche", e);
        }
    }
}
