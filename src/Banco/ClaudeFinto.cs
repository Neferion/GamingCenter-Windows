using System.Text.Json.Nodes;
using GamingCenter.Motore;

namespace GamingCenter.Banco;

/// <summary>
/// Un server che parla come l'API di Anthropic, per provare l'assistente senza chiave e senza spendere: ragiona, usa gli strumenti,
/// risponde a pezzetti, e controlla che la conversazione gli torni indietro intatta come fa quello vero.
/// </summary>
internal static class ClaudeFinto
{
    public static List<JsonNode> Domande { get; } = [];

    public static void Metti(WebApplication app)
    {
        app.MapGet("/finto/v1/models", (HttpRequest r) => Buona(r) ? Results.Json(new { data = Array.Empty<object>() }) : Errore(401, "authentication_error", "invalid x-api-key"));
        app.MapGet("/finto/domande", () => Domande);
        app.MapPost("/finto/v1/messages", async (HttpContext c) =>
        {
            if (!Buona(c.Request))
            {
                await Errore(401, "authentication_error", "invalid x-api-key").ExecuteAsync(c);
                return;
            }
            var domanda = JsonNode.Parse(await new StreamReader(c.Request.Body).ReadToEndAsync())!;
            Domande.Add(domanda.DeepClone());
            if (Sbagliata(domanda) is { } guaio)
            {
                await Errore(400, "invalid_request_error", guaio).ExecuteAsync(c);
                return;
            }
            var messaggi = domanda["messages"]!.AsArray();
            var ultima = messaggi[^1]!["content"]!;
            var testo = ultima is JsonValue ? (string)ultima! : "";
            if (testo.Contains("crediti", StringComparison.Ordinal))
            {
                await Errore(400, "invalid_request_error", "Your credit balance is too low to access the Anthropic API.").ExecuteAsync(c);
                return;
            }
            c.Response.ContentType = "text/event-stream";
            var n = 0;
            await Evento(c, new JsonObject { ["type"] = "message_start", ["message"] = new JsonObject { ["id"] = "msg_finto", ["role"] = "assistant", ["content"] = new JsonArray() } });
            await Blocco(c, n++, new JsonObject { ["type"] = "thinking", ["thinking"] = "", ["signature"] = "" },
                Delta("thinking_delta", "thinking", "Vediamo "), Delta("thinking_delta", "thinking", "cosa serve."), Delta("signature_delta", "signature", $"firma{messaggi.Count}"));
            if (testo.Length > 0)
            {
                await Blocco(c, n++, Uso("t1", "i_miei_giochi"));
                await Blocco(c, n++, Uso("t2", "cerca_su_steam"), Delta("input_json_delta", "partial_json", "{\"testo\": \"stardew"), Delta("input_json_delta", "partial_json", " valley\"}"));
                await Fine(c, "tool_use");
                return;
            }
            var risposta = Lingua.InInglese ? "With only an hour I'd leave Baldur's Gate 3 alone: that's just enough for one fight.\n\n" +
                "I'd open **Stardew Valley**. You haven't touched it since November, it's small and it suits short evenings. " +
                "If you want something faster, Cyberpunk 2077 is fine, but Steam has to finish the update first.\n\n- Stardew Valley: calm\n- Cyberpunk 2077: lively\n- ELDEN RING: only if you're patient"
                : "Con un'ora sola lascerei stare Baldur's Gate 3: è giusto il tempo di un combattimento.\n\n" +
                "Io aprirei **Stardew Valley**. Non lo tocchi da novembre, pesa poco e si presta alle serate corte. " +
                "Se invece vuoi un giro più intenso, Cyberpunk 2077 va bene, ma prima Steam deve finire l'aggiornamento.\n\n- Stardew Valley: calmo\n- Cyberpunk 2077: movimentato\n- ELDEN RING: solo se hai pazienza";
            var pezzi = risposta.Split(' ').Select(p => Delta("text_delta", "text", p + " ")).ToArray();
            if (ultima.AsArray().Any(b => ((string?)b?["content"] ?? "").Contains("sotto la risposta", StringComparison.Ordinal)))
            {
                await Blocco(c, n++, new JsonObject { ["type"] = "text", ["text"] = "" }, Delta("text_delta", "text", Lingua.InInglese ? "Have fun." : "Buona serata."));
                await Fine(c, "end_turn");
                return;
            }
            await Blocco(c, n++, new JsonObject { ["type"] = "text", ["text"] = "" }, pezzi);
            await Blocco(c, n++, Uso("t3", "proponi"), Delta("input_json_delta", "partial_json",
                "{\"pulsanti\":[{\"cosa\":\"gioca\",\"id\":\"413150\"},{\"cosa\":\"installa_programma\",\"id\":\"teamspeak\"},{\"cosa\":\"gioca\",\"id\":\"999\"}]}"));
            await Fine(c, "tool_use");
        });
    }

    private static bool Buona(HttpRequest r) => r.Headers["x-api-key"] == "sk-ant-buona" && r.Headers["anthropic-version"] == "2026-10-21";

    /// <summary>I controlli del server vero che è più facile sbagliare.</summary>
    private static string? Sbagliata(JsonNode domanda)
    {
        if (domanda["temperature"] is not null || domanda["tool_choice"] is not null)
        {
            return "parametri non accettati";
        }
        var messaggi = domanda["messages"]!.AsArray();
        for (var i = 0; i < messaggi.Count; i++)
        {
            if ((string?)messaggi[i]!["role"] != (i % 2 == 0 ? "user" : "assistant"))
            {
                return $"i ruoli non si alternano al messaggio {i}";
            }
            if (i % 2 == 1)
            {
                var ragionamento = messaggi[i]!["content"]![0]!;
                if ((string?)ragionamento["thinking"] != "Vediamo cosa serve." || (string?)ragionamento["signature"] != $"firma{i}")
                {
                    return "bound to a different conversation";
                }
                var usi = messaggi[i]!["content"]!.AsArray().Where(b => (string?)b!["type"] == "tool_use").Select(b => (string?)b!["id"]);
                var esiti = i + 1 < messaggi.Count && messaggi[i + 1]!["content"] is JsonArray a ? a.Select(b => (string?)b!["tool_use_id"]) : [];
                if (!usi.SequenceEqual(esiti))
                {
                    return "tool_use senza il suo tool_result";
                }
            }
        }
        return (string?)messaggi[^1]!["role"] == "user" ? null : "la conversazione deve finire con la persona";
    }

    private static IResult Errore(int codice, string tipo, string testo) =>
        Results.Json(new { type = "error", error = new { type = tipo, message = testo } }, statusCode: codice);

    private static JsonObject Uso(string id, string nome) => new() { ["type"] = "tool_use", ["id"] = id, ["name"] = nome, ["input"] = new JsonObject() };

    private static JsonObject Delta(string tipo, string campo, string valore) => new() { ["type"] = tipo, [campo] = valore };

    private static async Task Blocco(HttpContext c, int n, JsonObject inizio, params JsonObject[] pezzi)
    {
        await Evento(c, new JsonObject { ["type"] = "content_block_start", ["index"] = n, ["content_block"] = inizio });
        foreach (var pezzo in pezzi)
        {
            await Evento(c, new JsonObject { ["type"] = "content_block_delta", ["index"] = n, ["delta"] = pezzo });
            await Task.Delay(25);
        }
        await Evento(c, new JsonObject { ["type"] = "content_block_stop", ["index"] = n });
    }

    private static async Task Fine(HttpContext c, string motivo)
    {
        await Evento(c, new JsonObject { ["type"] = "message_delta", ["delta"] = new JsonObject { ["stop_reason"] = motivo } });
        await Evento(c, new JsonObject { ["type"] = "message_stop" });
    }

    private static async Task Evento(HttpContext c, JsonObject dati)
    {
        await c.Response.WriteAsync($"event: {(string?)dati["type"]}\ndata: {dati.ToJsonString()}\n\n");
        await c.Response.Body.FlushAsync();
    }
}
