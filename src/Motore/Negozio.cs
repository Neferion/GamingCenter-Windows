using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace GamingCenter.Motore;

/// <summary>Un trailer: l'indirizzo in streaming, il fermo immagine e l'assaggio muto di pochi secondi.</summary>
public sealed record Trailer(string Nome, string Video, string? Fermo, string? Assaggio);

public sealed record Foto(string Piccola, string Grande);

public sealed record Giudizio(string Testo, int Percento, int Quanti);

public sealed record Prezzo(string Testo, string? Pieno, int Sconto);

public sealed record Novita(string Titolo, string Testo, long Quando, string Indirizzo);

/// <summary>La scheda di un gioco sul negozio di Steam.</summary>
public sealed record Articolo(int Id, string Nome)
{
    /// <summary>0 gioco, 1 demo, 2 mod, 6 programma, 10 hardware, 12 beta. Null se Steam non lo dice.</summary>
    public int? Tipo { get; init; }
    public string Descrizione { get; init; } = "";
    public string[] Sviluppatori { get; init; } = [];
    public string[] Editori { get; init; } = [];
    public long Uscita { get; init; }
    public bool Atteso { get; init; }
    public bool Gratis { get; init; }
    public bool Vietato { get; init; }
    public Prezzo? Prezzo { get; init; }
    public Giudizio? Giudizio { get; init; }
    public string[] Etichette { get; init; } = [];
    public string? Copertina { get; init; }
    public string? Sfondo { get; init; }
    public string? Testata { get; init; }
    public string? Manifesto { get; init; }
    public Trailer[] Trailer { get; init; } = [];
    public Foto[] Foto { get; init; } = [];

    /// <summary>Quando è stata scaricata, per sapere se è vecchia.</summary>
    public long Preso { get; init; }

    /// <summary>Falso per i numeri che il negozio non conosce, o non mostra più.</summary>
    public bool Esiste => Nome.Length > 0;

    public bool EUnGioco => Tipo is null or 0 or 1 or 2 or 12;
}

public sealed record Vetrina(string Titolo, string Testo, IReadOnlyList<Articolo> Giochi);

/// <summary>
/// Il negozio di Steam, dalle pagine che Steam lascia leggere a tutti: nomi, immagini, foto, trailer e giudizi.
/// Non serve nessuna chiave e non si manda nessun account. Quello che arriva resta in una cartella, per aprirsi subito
/// la volta dopo e per funzionare anche senza rete. Descrizioni, generi e prezzi sono scritti nella lingua della finestra e per il Paese
/// impostato in Windows: ogni lingua ha la sua cartella.
/// </summary>
public sealed partial class Negozio(HttpClient rete, string cartella, TimeProvider? orologio = null)
{
    private const string Api = "https://api.steampowered.com/";
    private const string Immagini = "https://shared.akamai.steamstatic.com/store_item_assets/";
    private const string Video = "https://video.akamai.steamstatic.com/store_trailers/";
    private const int PerVolta = 50;

    private static readonly TimeSpan Fresco = TimeSpan.FromHours(20);

    // Nudità, contenuti sessuali e simili: vere, ma non aiutano a scegliere un gioco
    private static readonly HashSet<int> DaTacere = [5611, 6650, 9130, 12095, 24904];

    private static readonly object Tutto = new
    {
        include_assets = true,
        include_release = true,
        include_trailers = true,
        include_screenshots = true,
        include_basic_info = true,
        include_reviews = true,
        include_platforms = true,
        include_tag_count = 6,
    };

    private readonly TimeProvider orologio = orologio ?? TimeProvider.System;
    private readonly Dictionary<(string Lingua, int Numero), Articolo> noti = [];
    private readonly Dictionary<string, Dictionary<int, string>> etichette = [];
    private readonly Lock chiave = new();

    /// <summary>
    /// Le schede di tanti giochi insieme. Quelle recenti vengono dal disco; se Steam non risponde vanno bene anche le vecchie.
    /// I giochi che il negozio non conosce non ci sono.
    /// </summary>
    public async Task<IReadOnlyDictionary<int, Articolo>> Articoli(IEnumerable<int> numeri, CancellationToken stop = default)
    {
        var chiesti = numeri.Distinct().ToList();
        try
        {
            await Rinfresca(chiesti, stop);
        }
        catch (Problema)
        {
            // Senza rete si va avanti con quello che c'è
        }
        return Pronti(chiesti);
    }

    /// <summary>Le schede che ci sono già, anche vecchie, senza toccare la rete.</summary>
    public IReadOnlyDictionary<int, Articolo> Pronti(IEnumerable<int> numeri) =>
        numeri.Distinct().Select(Noto).OfType<Articolo>().Where(a => a.Esiste).ToDictionary(a => a.Id);

    /// <summary>Scarica le schede che mancano o sono vecchie. Vero se è arrivato qualcosa. Problema se Steam non risponde.</summary>
    public async Task<bool> Rinfresca(IEnumerable<int> numeri, CancellationToken stop)
    {
        var vecchi = numeri.Distinct().Where(n => !Recente(Noto(n))).ToList();
        foreach (var gruppo in vecchi.Chunk(PerVolta))
        {
            await Scarica(gruppo, stop);
        }
        return vecchi.Count > 0;
    }

    /// <summary>La scheda di un gioco solo, o null se il negozio non la mostra.</summary>
    public async Task<Articolo?> Articolo(int numero, CancellationToken stop = default)
    {
        if (!Recente(Noto(numero)))
        {
            try
            {
                await Scarica([numero], stop);
            }
            catch (Problema) when (Noto(numero) is { Esiste: true })
            {
            }
        }
        return Noto(numero) is { Esiste: true } articolo ? articolo : null;
    }

    public async Task<IReadOnlyList<Articolo>> Cerca(string testo, CancellationToken stop = default)
    {
        testo = testo.Trim();
        if (testo.Length < 2)
        {
            return [];
        }
        var risposta = await Chiedi($"https://store.steampowered.com/api/storesearch/?l={Parlata(Lingua.Codice)}&cc={Lingua.Paese}&term={Uri.EscapeDataString(testo)}", stop);
        var numeri = Elenco(risposta?["items"]).Where(v => Parola(v["type"]) == "app").Select(v => (int)Intero(v["id"])).ToList();
        var schede = await Articoli(numeri, stop);
        return [.. numeri.Distinct().Where(schede.ContainsKey).Select(n => schede[n]).Where(a => a is { EUnGioco: true, Vietato: false })];
    }

    /// <summary>Cosa va forte adesso, per chi vuole scoprire qualcosa o ha un PC appena formattato.</summary>
    public async Task<IReadOnlyList<Vetrina>> Vetrine(CancellationToken stop = default)
    {
        var lingua = Lingua.Codice;
        var file = Path.Combine(CartellaDi(lingua), "vetrine.json");
        if (Dati.Leggi<VetrineSalvate>(file) is { } pronte && Adesso - pronte.Preso < Fresco.TotalSeconds / 4 && pronte.Elenco.Count > 0)
        {
            return pronte.Elenco;
        }
        var giocati = Classifica("ISteamChartsService/GetMostPlayedGames/v1/", new { context = Contesto(lingua) }, stop);
        var venduti = Classifica("IStoreTopSellersService/GetWeeklyTopSellers/v1/", new { country_code = Lingua.Paese, context = Contesto(lingua), page_count = 40 }, stop);
        var scontati = Interroga(lingua, new { released_only = true, type_filters = Giochi, price_filters = new { min_discount_percent = 50 } }, stop);
        var attesi = Interroga(lingua, new { coming_soon_only = true, type_filters = Giochi }, stop);
        var vetrine = new List<Vetrina>();
        Problema? guaio = null;
        // Restano in italiano anche nel file: si traducono quando si mostrano
        foreach (var (titolo, spiega, numeri) in new[]
        {
            ("I più giocati", "Quelli con più giocatori in questo momento, in tutto il mondo.", giocati),
            ("I più venduti", "La classifica della settimana nel tuo Paese.", venduti),
            ("In offerta", "A metà prezzo o anche meno.", scontati),
            ("In uscita", "I più attesi fra quelli non ancora usciti.", attesi),
        })
        {
            try
            {
                var scelti = (await numeri).Take(30).ToList();
                var schede = await Articoli(scelti, stop);
                var giochi = scelti.Where(schede.ContainsKey).Select(n => schede[n]).Where(a => a is { Tipo: 0, Vietato: false }).Take(18).ToList();
                if (giochi.Count > 0)
                {
                    vetrine.Add(new Vetrina(titolo, spiega, giochi));
                }
            }
            catch (Problema p)
            {
                guaio = p;
            }
        }
        if (vetrine.Count == 0)
        {
            return Dati.Leggi<VetrineSalvate>(file)?.Elenco ?? throw guaio ?? new Problema("Da Steam non è arrivato nessun gioco. Riprova fra poco.");
        }
        Dati.Scrivi(file, new VetrineSalvate(Adesso, vetrine));
        return vetrine;
    }

    /// <summary>Gli ultimi annunci di chi fa il gioco: di solito sono le note degli aggiornamenti.</summary>
    public async Task<IReadOnlyList<Novita>> Novita(int numero, CancellationToken stop = default)
    {
        var risposta = await Chiedi(
            $"{Api}ISteamNews/GetNewsForApp/v2/?appid={numero}&count=4&maxlength=320&feeds=steam_community_announcements", stop);
        return [.. Elenco(risposta?["appnews"]?["newsitems"]).Select(v => new Novita(
            Pulito(Parola(v["title"])),
            Pulito(Parola(v["contents"])),
            Intero(v["date"]),
            $"https://store.steampowered.com/news/app/{numero}/view/{Parola(v["gid"])}"))];
    }

    // --- Dentro ---

    private sealed record VetrineSalvate(long Preso, List<Vetrina> Elenco);

    /// <summary>La lingua, come la chiama Steam.</summary>
    private static string Parlata(string lingua) => lingua == Lingua.Italiano ? "italian" : "english";

    private static object Contesto(string lingua) => new { language = Parlata(lingua), country_code = Lingua.Paese, steam_realm = 1 };

    private static object Giochi => new { include_games = true };

    private long Adesso => orologio.GetUtcNow().ToUnixTimeSeconds();

    private bool Recente(Articolo? articolo) =>
        articolo is not null && Adesso - articolo.Preso < (articolo.Esiste ? Fresco : Fresco * 7).TotalSeconds;

    private string CartellaDi(string lingua) => lingua == Lingua.Italiano ? cartella : Path.Combine(cartella, lingua);

    private string FileDi(int numero, string lingua) => Path.Combine(CartellaDi(lingua), "giochi", numero.ToString(CultureInfo.InvariantCulture) + ".json");

    private Articolo? Noto(int numero)
    {
        var lingua = Lingua.Codice;
        lock (chiave)
        {
            if (noti.TryGetValue((lingua, numero), out var articolo))
            {
                return articolo;
            }
        }
        // Appena cambiata lingua c'è solo la scheda nell'altra: nome e copertina vanno bene, e intanto si richiede. Vecchia, così si rinfresca
        var letto = Dati.Leggi<Articolo>(FileDi(numero, lingua))
            ?? (Dati.Leggi<Articolo>(FileDi(numero, lingua == Lingua.Italiano ? Lingua.Inglese : Lingua.Italiano)) is { } altra ? altra with { Preso = 0 } : null);
        if (letto is not null)
        {
            lock (chiave)
            {
                noti.TryAdd((lingua, numero), letto);
            }
        }
        return letto;
    }

    private async Task Scarica(IReadOnlyCollection<int> numeri, CancellationToken stop)
    {
        // Può cambiare mentre si aspetta: si chiede, si legge e si salva tutto nella stessa
        var lingua = Lingua.Codice;
        var nomi = await Etichette(lingua, stop);
        var risposta = await Chiedi(Domanda("IStoreBrowseService/GetItems/v1/", new
        {
            ids = numeri.Select(n => new { appid = n }),
            context = Contesto(lingua),
            data_request = Tutto,
        }), stop);
        var arrivati = Elenco(risposta?["response"]?["store_items"]);
        if (arrivati.Count == 0)
        {
            throw new Problema("Steam non ha risposto come mi aspettavo. Riprova fra poco.");
        }
        var letti = arrivati.Select(v => Leggi(v, nomi, Adesso)).ToDictionary(a => a.Id);
        foreach (var numero in numeri)
        {
            var articolo = letti.GetValueOrDefault(numero) ?? new Articolo(numero, "") { Preso = Adesso };
            lock (chiave)
            {
                noti[(lingua, numero)] = articolo;
            }
            Dati.Scrivi(FileDi(numero, lingua), articolo);
        }
    }

    /// <summary>Da come lo scrive Steam a come lo usiamo noi.</summary>
    public static Articolo Leggi(JsonNode voce, IReadOnlyDictionary<int, string> nomi, long adesso)
    {
        var numero = (int)(Intero(voce["appid"]) is > 0 and var n ? n : Intero(voce["id"]));
        if (Intero(voce["success"]) != 1 || Parola(voce["name"]) is not { Length: > 0 } nome)
        {
            return new Articolo(numero, "") { Preso = adesso };
        }
        var immagini = voce["assets"];
        var forma = Parola(immagini?["asset_url_format"]);
        string? Figura(params string[] scelte) => forma.Length == 0 ? null : scelte
            .Select(s => Parola(immagini?[s]))
            .Where(f => f.Length > 0)
            .Select(f => Immagini + forma.Replace("${FILENAME}", f, StringComparison.Ordinal))
            .FirstOrDefault();
        var base_ = voce["basic_info"];
        var uscita = voce["release"];
        var prezzo = voce["best_purchase_option"];
        var giudizio = voce["reviews"]?["summary_filtered"];
        var descrittori = Elenco(voce["content_descriptorids"]).Select(d => Intero(d)).ToHashSet();
        return new Articolo(numero, nome.Trim())
        {
            Preso = adesso,
            Tipo = voce["type"] is null ? null : (int)Intero(voce["type"]),
            Descrizione = WebUtility.HtmlDecode(Parola(base_?["short_description"])).Trim(),
            Sviluppatori = [.. Elenco(base_?["developers"]).Select(s => Parola(s["name"]))],
            Editori = [.. Elenco(base_?["publishers"]).Select(s => Parola(s["name"]))],
            Uscita = Intero(uscita?["original_release_date"]) is > 0 and var prima ? prima : Intero(uscita?["steam_release_date"]),
            Atteso = Vero(uscita?["is_coming_soon"]),
            Gratis = Vero(voce["is_free"]),
            // 3 solo per adulti, 4 nudità frequente: non è roba da mettere in vetrina
            Vietato = descrittori.Contains(3) || descrittori.Contains(4),
            Prezzo = Parola(prezzo?["formatted_final_price"]) is { Length: > 0 } costo
                ? new Prezzo(costo, Parola(prezzo?["formatted_original_price"]) is { Length: > 0 } pieno ? pieno : null, (int)Intero(prezzo?["discount_pct"]))
                : null,
            Giudizio = Parola(giudizio?["review_score_label"]) is { Length: > 0 } parere
                ? new Giudizio(parere, (int)Intero(giudizio?["percent_positive"]), (int)Intero(giudizio?["review_count"]))
                : null,
            Etichette = [.. Elenco(voce["tagids"]).Select(t => (int)Intero(t)).Where(t => !DaTacere.Contains(t)).Select(t => nomi.GetValueOrDefault(t)).OfType<string>()],
            Copertina = Figura("library_capsule_2x", "library_capsule"),
            Sfondo = Figura("library_hero_2x", "library_hero"),
            Testata = Figura("header_2x", "header"),
            Manifesto = Figura("main_capsule_2x", "main_capsule", "header"),
            Trailer = [.. Elenco(voce["trailers"]?["highlights"]).Concat(Elenco(voce["trailers"]?["other_trailers"])).Select(LeggiTrailer).OfType<Trailer>()],
            Foto = [.. Elenco(voce["screenshots"]?["all_ages_screenshots"]).Select(f => LeggiFoto(Parola(f["filename"]))).OfType<Foto>()],
        };
    }

    private static Trailer? LeggiTrailer(JsonNode voce)
    {
        var video = Elenco(voce["adaptive_trailers"]).Where(v => Parola(v["encoding"]) == "hls_h264").Select(v => Parola(v["cdn_path"])).FirstOrDefault("");
        if (video.Length == 0)
        {
            return null;
        }
        var assaggio = Elenco(voce["microtrailer"]).Where(v => Parola(v["type"]) == "video/webm").Select(v => Parola(v["filename"])).FirstOrDefault("");
        var fermo = Parola(voce["screenshot_full"]) is { Length: > 0 } grande ? grande : Parola(voce["screenshot_medium"]);
        return new Trailer(
            NomeDiTrailer(Parola(voce["trailer_name"])),
            Video + video,
            fermo.Length > 0 ? $"{Immagini}steam/apps/{fermo}" : null,
            assaggio.Length > 0 ? Video + assaggio : null);
    }

    /// <summary>
    /// Certi editori lasciano il nome del file di lavorazione, come "038_2_1_UpdateTrailer_IT_PEGI 18_16x9_1080": così non dice niente a nessuno.
    /// </summary>
    public static string NomeDiTrailer(string nome)
    {
        nome = WebUtility.HtmlDecode(nome).Trim();
        return nome.Length == 0 || DaLavorazione().IsMatch(nome) ? "Trailer" : nome;
    }

    private static Foto? LeggiFoto(string file)
    {
        var punto = file.LastIndexOf(".jpg", StringComparison.OrdinalIgnoreCase);
        if (punto < 0)
        {
            return file.Length == 0 ? null : new Foto(Immagini + file, Immagini + file);
        }
        // L'originale può pesare 2 MB: Steam ne tiene pronte anche di più piccole
        return new Foto($"{Immagini}{file[..punto]}.600x338{file[punto..]}", $"{Immagini}{file[..punto]}.1920x1080{file[punto..]}");
    }

    private async Task<IReadOnlyDictionary<int, string>> Etichette(string lingua, CancellationToken stop)
    {
        lock (chiave)
        {
            if (etichette.TryGetValue(lingua, out var pronte))
            {
                return pronte;
            }
        }
        var file = Path.Combine(CartellaDi(lingua), "etichette.json");
        var trovate = Dati.Leggi<Dictionary<int, string>>(file);
        if (trovate is null)
        {
            try
            {
                var risposta = await Chiedi($"{Api}IStoreService/GetTagList/v1/?language={Parlata(lingua)}", stop);
                trovate = Elenco(risposta?["response"]?["tags"]).ToDictionary(t => (int)Intero(t["tagid"]), t => Parola(t["name"]));
                if (trovate.Count == 0)
                {
                    return trovate;
                }
                Dati.Scrivi(file, trovate);
            }
            catch (Problema)
            {
                // Senza etichette la scheda è solo un po' più corta
                return new Dictionary<int, string>();
            }
        }
        lock (chiave)
        {
            etichette[lingua] = trovate;
        }
        return trovate;
    }

    private async Task<IReadOnlyList<int>> Classifica(string servizio, object domanda, CancellationToken stop)
    {
        var risposta = await Chiedi(Domanda(servizio, domanda), stop);
        return [.. Elenco(risposta?["response"]?["ranks"]).Select(v => (int)Intero(v["appid"])).Where(n => n > 0)];
    }

    /// <summary>12 è l'ordine per popolarità di questi giorni.</summary>
    private async Task<IReadOnlyList<int>> Interroga(string lingua, object filtri, CancellationToken stop)
    {
        var risposta = await Chiedi(Domanda("IStoreQueryService/Query/v1/", new
        {
            query = new { start = 0, count = 30, sort = 12, filters = filtri },
            context = Contesto(lingua),
        }), stop);
        return [.. Elenco(risposta?["response"]?["ids"]).Select(v => (int)Intero(v["appid"])).Where(n => n > 0)];
    }

    private static string Domanda(string servizio, object domanda) =>
        $"{Api}{servizio}?input_json={Uri.EscapeDataString(JsonSerializer.Serialize(domanda))}";

    private async Task<JsonNode?> Chiedi(string indirizzo, CancellationToken stop)
    {
        for (var prova = 1; ; prova++)
        {
            try
            {
                using var risposta = await rete.GetAsync(indirizzo, stop);
                if (risposta.IsSuccessStatusCode)
                {
                    return JsonNode.Parse(await risposta.Content.ReadAsStringAsync(stop));
                }
                if (risposta.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    throw new Problema("Steam chiede di rallentare. Riprova fra qualche minuto.");
                }
                if (prova == 2 || (int)risposta.StatusCode < 500)
                {
                    throw new Problema($"Steam risponde con l'errore {(int)risposta.StatusCode}. Riprova fra poco.");
                }
            }
            catch (Exception e) when (e is HttpRequestException or JsonException || (e is TaskCanceledException && !stop.IsCancellationRequested))
            {
                if (prova == 2)
                {
                    throw new Problema("Non riesco a raggiungere Steam. Controlla la connessione e riprova.", e);
                }
            }
            await Task.Delay(700, stop);
        }
    }

    private static string Pulito(string testo)
    {
        testo = Attaccati().Replace(WebUtility.HtmlDecode(Segni().Replace(testo, " ")), " ");
        return Spazi().Replace(testo, " ").Trim();
    }

    private static List<JsonNode> Elenco(JsonNode? voce) => voce is JsonArray elenco ? [.. elenco.OfType<JsonNode>()] : [];

    private static string Parola(JsonNode? voce) => voce is JsonValue valore ? valore.ToString() : "";

    private static long Intero(JsonNode? voce) =>
        voce is JsonValue && long.TryParse(voce.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var numero) ? numero : 0;

    private static bool Vero(JsonNode? voce) => voce is JsonValue valore && valore.TryGetValue<bool>(out var si) && si;

    // I tag di HTML e di Steam, come [b] o [img], e gli indirizzi delle immagini che contengono
    [GeneratedRegex(@"\[img[^\]]*\].*?\[/img\]|\{STEAM_CLAN_IMAGE\}\S*|<[^>]+>|\[/?[a-z0-9*]+[^\]]*\]", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Segni();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spazi();

    // Steam toglie gli a capo degli annunci, e le frasi restano attaccate: "finita.Ora"
    [GeneratedRegex(@"(?<=\p{Ll}[.!?])(?=\p{Lu})")]
    private static partial Regex Attaccati();

    [GeneratedRegex(@"^\d{2,}_|_\d{3,4}p?(_|$)|16x9|^[A-Za-z0-9]+(_[A-Za-z0-9.]+){3,}$|\.(mp4|mov|webm)$", RegexOptions.IgnoreCase)]
    private static partial Regex DaLavorazione();
}
