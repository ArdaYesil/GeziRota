using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GeziRota.Services;

/// <summary>Gemini isteği başarısız olduğunda, kullanıcıya gösterilebilecek Türkçe açıklamayla fırlatılır.</summary>
public class GeminiException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Model yoğun, sınırı dolu ya da cevap vermiyor: başka modelle denenebilir.</summary>
public sealed class GeminiBusyException(string message, Exception? inner = null) : GeminiException(message, inner);

/// <summary>Konuşmadaki tek mesaj. Rol: "user" (kullanıcı) ya da "model" (yapay zekâ).</summary>
public sealed record GeminiMessage(string Role, string Text);

/// <summary>
/// Google Gemini API istemcisi: tek seferde (JSON şemalı) ya da parça parça (akış) metin üretir.
/// Asıl model yoğunsa istek kendiliğinden hızlı modele gider ve bir süre orada kalır.
/// Anahtar her istekte yeniden okunur; Ayarlar'da değişince uygulamayı yeniden başlatmak gerekmez.
/// Belge: https://aistudio.google.com/api-reference/generate-content
/// </summary>
public sealed class GeminiClient(Func<string> apiKey, string model, string fastModel)
{
    private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models/";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(120) };

    // İlk yazının gelmesi için beklenen süreler ve yazı başladıktan sonraki en uzun sessizlik
    private static readonly TimeSpan MainWait = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan FastWait = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan IdleWait = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan BusyPeriod = TimeSpan.FromMinutes(5);
    private static DateTime _busyUntil;

    private (string name, TimeSpan wait)[] Attempts() => DateTime.UtcNow < _busyUntil
        ? [(fastModel, FastWait)]
        : [(model, MainWait), (fastModel, FastWait)];

    /// <summary>Cevabın tamamını bekler; şema verilirse cevap o şemaya uygun JSON olur.</summary>
    public async Task<string> GenerateAsync(string system, IEnumerable<GeminiMessage> messages, int maxTokens,
        JsonNode? jsonSchema, CancellationToken ct)
    {
        var body = Body(system, messages, maxTokens, jsonSchema);
        var attempts = Attempts();
        for (var i = 0; ; i++)
        {
            try
            {
                var sb = new StringBuilder();
                string? end = null;
                await foreach (var (text, finish) in ReadAsync(attempts[i].name, attempts[i].wait, body, ct).ConfigureAwait(false))
                {
                    sb.Append(text);
                    end = finish ?? end;
                }
                if (end == "MAX_TOKENS") throw new GeminiException("Gemini'nin cevabı yarım kaldı.");
                return sb.ToString();
            }
            catch (GeminiBusyException) when (i < attempts.Length - 1) { _busyUntil = DateTime.UtcNow + BusyPeriod; }
        }
    }

    /// <summary>Cevabı yazıldıkça parça parça verir.</summary>
    public async IAsyncEnumerable<string> StreamAsync(string system, IEnumerable<GeminiMessage> messages, int maxTokens,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var body = Body(system, messages, maxTokens, null);
        var attempts = Attempts();
        for (var i = 0; i < attempts.Length; i++)
        {
            await using var parts = ReadAsync(attempts[i].name, attempts[i].wait, body, ct).GetAsyncEnumerator(ct);
            var any = false;
            while (true)
            {
                try { if (!await parts.MoveNextAsync().ConfigureAwait(false)) yield break; }
                // Ekrana yazı çıktıysa baştan başlanmaz, hata gösterilir
                catch (GeminiBusyException) when (!any && i < attempts.Length - 1)
                {
                    _busyUntil = DateTime.UtcNow + BusyPeriod;
                    break;
                }
                if (parts.Current.text.Length == 0) continue;
                any = true;
                yield return parts.Current.text;
            }
        }
    }

    /// <summary>Tek modelden akışı okur (sunucu olayları: "data: {...}" satırları).</summary>
    private async IAsyncEnumerable<(string text, string? finish)> ReadAsync(string name, TimeSpan wait, JsonObject body,
        [EnumeratorCancellation] CancellationToken ct)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timer.CancelAfter(wait);
        using var resp = await SendAsync(name, body, timer.Token, ct).ConfigureAwait(false);
        using var reader = new StreamReader(await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), Encoding.UTF8);
        var any = false;
        while (true)
        {
            string? line;
            try { line = await reader.ReadLineAsync(timer.Token).ConfigureAwait(false); }
            catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) { throw Busy(ex); }
            catch (Exception ex) when (ex is HttpRequestException or IOException) { throw Unreachable(ex); }
            if (line == null) break;
            if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;

            var (text, finish) = ParseChunk(line[5..]);
            any |= text.Length > 0;
            if (any) timer.CancelAfter(IdleWait);
            yield return (text, finish);
            CheckFinish(finish);
        }
        if (!any) throw new GeminiException("Gemini boş cevap döndürdü.");
    }

    // ------------------------------------------------------------------ İstek

    private static JsonObject Body(string system, IEnumerable<GeminiMessage> messages, int maxTokens, JsonNode? jsonSchema)
    {
        var config = new JsonObject
        {
            ["maxOutputTokens"] = maxTokens,
            ["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = "LOW" }   // hızlı cevap için az düşünsün
        };
        if (jsonSchema != null)
        {
            config["responseMimeType"] = "application/json";
            config["responseJsonSchema"] = jsonSchema.DeepClone();
        }
        return new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = Parts(system) },
            ["contents"] = new JsonArray([.. messages.Select(m => new JsonObject { ["role"] = m.Role, ["parts"] = Parts(m.Text) })]),
            ["generationConfig"] = config
        };
    }

    private static JsonArray Parts(string text) => [new JsonObject { ["text"] = text }];

    private async Task<HttpResponseMessage> SendAsync(string name, JsonObject body, CancellationToken timer, CancellationToken ct)
    {
        var key = apiKey().Trim();
        if (key.Length == 0) throw new GeminiException("Gemini API anahtarı girilmemiş.");

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}{name}:streamGenerateContent?alt=sse")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        // Anahtar adreste değil başlıkta gider; böylece adres kayıtlarında görünmez
        if (!req.Headers.TryAddWithoutValidation("x-goog-api-key", key))
            throw new GeminiException("Gemini API anahtarı geçersiz.");

        try
        {
            var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timer).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode) return resp;
            using (resp)
            {
                var status = (int)resp.StatusCode;
                var message = ErrorText(status, await resp.Content.ReadAsStringAsync(timer).ConfigureAwait(false));
                throw status is 404 or 429 or >= 500 ? new GeminiBusyException(message) : new GeminiException(message);
            }
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) { throw Busy(ex); }
        catch (Exception ex) when (ex is HttpRequestException or IOException) { throw Unreachable(ex); }
    }

    private static GeminiBusyException Busy(Exception ex) => new("Gemini şu an yoğun, biraz sonra tekrar dene.", ex);

    private static GeminiException Unreachable(Exception ex) =>
        new("Gemini'ye ulaşılamadı (internet bağlantısını kontrol et).", ex);

    // ------------------------------------------------------------------ Yanıt (test edilebilsin diye herkese açık)

    /// <summary>HTTP hatasını kullanıcının anlayacağı bir cümleye çevirir.</summary>
    public static string ErrorText(int status, string json) => status switch
    {
        _ when json.Contains("API_KEY_INVALID") || status == 401 => "Gemini API anahtarı geçersiz.",
        _ when json.Contains("FREE_TIER_VERIFICATION_REQUIRED") => "Google bu proje için doğrulama istiyor (AI Studio → Projects).",
        403 => "Gemini API anahtarının bu modele izni yok.",
        404 => "Gemini modeli bulunamadı.",
        429 => "Gemini'nin ücretsiz istek sınırı doldu, biraz sonra tekrar dene.",
        >= 500 => "Gemini şu an yoğun, biraz sonra tekrar dene.",
        _ => $"Gemini isteği kabul etmedi (HTTP {status})."
    };

    /// <summary>Yanıttaki metni (düşünme kısımları hariç) ve bitiş nedenini çıkarır.</summary>
    public static (string text, string? finish) ParseChunk(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("promptFeedback", out var fb) && fb.TryGetProperty("blockReason", out _))
                return ("", "SAFETY");
            if (!root.TryGetProperty("candidates", out var list) || list.GetArrayLength() == 0) return ("", null);

            var c = list[0];
            var sb = new StringBuilder();
            if (c.TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var parts))
                foreach (var p in parts.EnumerateArray())
                    if (!(p.TryGetProperty("thought", out var th) && th.ValueKind == JsonValueKind.True) && p.TryGetProperty("text", out var t))
                        sb.Append(t.GetString());
            return (sb.ToString(), c.TryGetProperty("finishReason", out var f) ? f.GetString() : null);
        }
        catch (JsonException ex) { throw new GeminiException("Gemini yanıtı okunamadı.", ex); }
    }

    private static void CheckFinish(string? finish)
    {
        if (finish is null or "STOP" or "MAX_TOKENS" or "FINISH_REASON_UNSPECIFIED") return;
        throw new GeminiException("Yapay zekâ bu isteği yanıtlamadı.");
    }
}
