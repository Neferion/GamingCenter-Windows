using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using GamingCenter.Banco;
using GamingCenter.Motore;
using Microsoft.Extensions.FileProviders;

// dotnet run --project src/Banco -- [cartella di Steam] [porta]
var steam = args.ElementAtOrDefault(0);
var porta = args.ElementAtOrDefault(1) ?? "5177";
var pagine = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../App/web"));
var catalogo = Catalogo.Carica();
var sistema = new SistemaFinto(steam, catalogo);
var winget = new WingetFinto(sistema, catalogo);
using var centro = new Centro(Environment.GetEnvironmentVariable("GC_CARTELLA") ?? Path.Combine(Path.GetTempPath(), "gc-banco"), sistema, winget,
    anthropic: Environment.GetEnvironmentVariable("GC_ANTHROPIC") ?? $"http://127.0.0.1:{porta}/finto");

var fili = WebApplication.CreateBuilder();
fili.Logging.ClearProviders();
fili.WebHost.UseUrls($"http://127.0.0.1:{porta}");
var app = fili.Build();
app.UseWebSockets();

// La finestra parla con window.chrome.webview, che qui non c'è: lo si finge con un WebSocket
const string ponte = """
    <script>
    (() => {
        const ascolta = [], attesa = [];
        const filo = new WebSocket(`ws://${location.host}/banco`);
        filo.onopen = () => attesa.splice(0).forEach(m => filo.send(m));
        filo.onmessage = e => ascolta.forEach(f => f({ data: JSON.parse(e.data) }));
        Object.defineProperty(window, "chrome", { value: { webview: {
            postMessage: m => { const t = JSON.stringify(m); filo.readyState === 1 ? filo.send(t) : attesa.push(t); },
            addEventListener: (_, f) => ascolta.push(f),
        } } });
    })();
    </script>
    """;
app.MapGet("/", async () => Results.Content((await File.ReadAllTextAsync(Path.Combine(pagine, "index.html")))
    .Replace("<head>", "<head>" + ponte, StringComparison.Ordinal), "text/html; charset=utf-8"));

app.MapGet("/steam/{id}/{quale}", (string id, string quale) => Figura($"/steam/{id}/{quale}"));
app.MapGet("/programma/{id}", (string id) => Figura($"/programma/{id}"));
app.MapGet("/cattura/{chiave}/{quanto}", (string chiave, string quanto) => Figura($"/cattura/{chiave}/{quanto}"));
async Task<IResult> Figura(string dove) => await centro.Figure.Trova(dove) is { } figura ? Results.Bytes(figura.Dati, figura.Tipo) : Results.NotFound();

// Per le prove: cambia il finto Windows da fuori
app.MapPost("/finto/gioco/{id:int}", (int id) => { sistema.GiocoAcceso = id; });
app.MapPost("/finto/steam", (string? dove) => { sistema.CartellaSteam = dove; });
app.MapPost("/finto/steam/aperto/{si:bool}", (bool si) => { sistema.SteamAperto = si; });
app.MapPost("/finto/winget", (string? guasto) => { winget.Guasto = guasto; });
app.MapPost("/finto/scheda", (string nome, string driver) => { sistema.Pc = sistema.Pc with { SchedaVideo = nome, Driver = driver }; });
app.MapPost("/finto/nuova", (string versione) => centro.Avvisa("nuova", versione));
app.MapGet("/finto/aperti", () => sistema.Aperti);
ClaudeFinto.Metti(app);

app.Map("/banco", async contesto =>
{
    using var filo = await contesto.WebSockets.AcceptWebSocketAsync();
    var posta = Channel.CreateUnbounded<string>();
    void Manda(string messaggio) => posta.Writer.TryWrite(messaggio);
    centro.Manda += Manda;
    var spedisci = Task.Run(async () =>
    {
        await foreach (var messaggio in posta.Reader.ReadAllAsync())
        {
            await filo.SendAsync(Encoding.UTF8.GetBytes(messaggio), WebSocketMessageType.Text, true, CancellationToken.None);
        }
    });
    var pezzo = new byte[64 * 1024];
    try
    {
        while (filo.State == WebSocketState.Open)
        {
            var testo = new StringBuilder();
            WebSocketReceiveResult arrivo;
            do
            {
                arrivo = await filo.ReceiveAsync(pezzo, contesto.RequestAborted);
                testo.Append(Encoding.UTF8.GetString(pezzo, 0, arrivo.Count));
            }
            while (!arrivo.EndOfMessage);
            if (arrivo.MessageType == WebSocketMessageType.Close)
            {
                break;
            }
            _ = Task.Run(async () => Manda(await centro.Rispondi(testo.ToString())));
        }
    }
    catch (Exception e) when (e is WebSocketException or OperationCanceledException)
    {
    }
    centro.Manda -= Manda;
    posta.Writer.Complete();
    await spedisci.ContinueWith(_ => { });
});

app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(pagine), OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-store" });
centro.PerLaFinestra += cosa =>
{
    Console.WriteLine($"  · finestra: {cosa}");
    // La finestra vera chiede, se la persona non ha già scelto
    if ((cosa == "riduci" && centro.Scelte.Riducendo == Sparendo.Chiedi) || (cosa == "chiudi" && centro.Scelte.Chiudendo == Sparendo.Chiedi))
    {
        centro.Avvisa("domanda", new { cosa, lavori = centro.Programmi.Lavori().Where(l => l.InCorso).Select(l => l.Nome) });
    }
};
centro.Comincia();
Console.WriteLine($"Banco pronto: http://127.0.0.1:{porta}");
app.Run();
