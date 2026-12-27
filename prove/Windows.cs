using GamingCenter.Motore;

namespace GamingCenter.Prove;

/// <summary>Un Windows finto, con il menu Start che si scrive a mano.</summary>
internal sealed class Windows(string? steam = null) : ISistema
{
    public List<string> Menu { get; } = [];
    public string? CartellaSteam => steam;
    public uint AccountSteam => 0;
    public int GiocoAcceso => 0;
    public Pc Pc => new("", "", "", 0, "");

    public IReadOnlyList<VoceMenu> MenuStart() => [.. Menu.Select(n => new VoceMenu(n, n))];

    public void Avvia(VoceMenu voce)
    {
    }

    public byte[]? Icona(VoceMenu voce) => null;

    public string? Comando(string nome, string pacchetto) => null;

    public string? File(string percorso) => null;

    public void AvviaFile(string percorso)
    {
    }

    public void Apri(string indirizzo)
    {
    }

    public void ApriCartella(string cartella)
    {
    }

    public byte[] Cifra(byte[] dati) => dati;

    public byte[] Decifra(byte[] dati) => dati;
}
