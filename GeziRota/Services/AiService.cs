using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using GeziRota.Models;
using Microsoft.Extensions.AI;

namespace GeziRota.Services;

/// <summary>
/// Gömülü yapay zekâ: Claude ile kişiye özel gezi önerisi ve sohbet asistanı.
/// Anahtar yoksa ya da internet yoksa çevrimdışı öneri motoruna düşer.
/// </summary>
public static class AiService
{
    public const string Model = "claude-opus-5-5";

    /// <summary>Ayarlarda anahtar varsa onu, yoksa ortam değişkeni / `ant auth login` profilini kullanır.</summary>
    public static AnthropicClient CreateClient()
    {
        var key = AppSettings.Current.ApiKey;
        return string.IsNullOrWhiteSpace(key) ? new AnthropicClient() : new AnthropicClient { ApiKey = key.Trim() };
    }

    public static bool HasExplicitKey =>
        !string.IsNullOrWhiteSpace(AppSettings.Current.ApiKey) ||
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY"));

    // ------------------------------------------------------------------ Öneriler

    public static async Task<(List<Recommendation> list, string? warning)> RecommendAsync(TripRequest req, CancellationToken ct)
    {
        try
        {
            // Arayüz donmasın diye istek arka planda çalışır
            var list = await Task.Run(() => RecommendWithClaudeAsync(req, ct), ct);
            if (list.Count > 0) return (list, null);
            return (OfflineRecommender.Recommend(req), "Yapay zekâ geçerli bir öneri döndürmedi; çevrimdışı öneriler gösteriliyor.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return (OfflineRecommender.Recommend(req),
                "Yapay zekâya ulaşılamadı, çevrimdışı öneriler gösteriliyor. (Ayarlar'dan API anahtarı girebilirsiniz.) Ayrıntı: " + ShortError(ex));
        }
    }

    private static string ShortError(Exception ex)
    {
        var msg = ex.Message.Replace("\r", " ").Replace("\n", " ");
        return msg.Length > 160 ? msg[..160] + "…" : msg;
    }

    private static List<City> Candidates(TripRequest req) => TravelRepository.Cities
        .Where(c => c.Id != req.Origin.Id && (!req.DomesticOnly || c.IsDomestic))
        .ToList();

    private static async Task<List<Recommendation>> RecommendWithClaudeAsync(TripRequest req, CancellationToken ct)
    {
        var candidates = Candidates(req);
        var client = CreateClient();

        var catalog = new StringBuilder();
        foreach (var c in candidates)
        {
            var km = (int)TravelRepository.Distance(req.Origin, c);
            var ways = new List<string>();
            if (req.Origin.HasAirport && c.HasAirport && km > 250) ways.Add("uçak");
            if (req.Origin.IsDomestic && c.IsDomestic && km < 1600) ways.Add("otobüs");
            if (req.Origin.HasTrain && c.HasTrain && c.IsDomestic) ways.Add("tren");
            catalog.AppendLine($"- id={c.Id} | {c.Name}, {c.Country} | etiketler: {c.Tags} | en iyi sezon: {c.BestSeason} | " +
                               $"~{km} km | ulaşım: {(ways.Count == 0 ? "doğrudan yok" : string.Join("/", ways))} | yerler: {c.Attractions.Replace("|", ", ")}");
        }

        int count = req.Surprise ? 1 : 3;
        var user = new StringBuilder();
        user.AppendLine($"Kalkış şehri: {req.Origin.Name}");
        user.AppendLine($"Tarih: {req.Start:dd MMMM yyyy dddd} – {req.End:dd MMMM yyyy dddd} ({req.Nights} gece)");
        user.AppendLine($"Kişi sayısı: {req.People}");
        user.AppendLine(req.Budget > 0 ? $"Toplam bütçe (ulaşım+konaklama dahil): {req.Budget:N0} TL" : "Bütçe: belirtilmedi");
        user.AppendLine($"İlgi alanları: {(req.Interests.Count == 0 ? "belirtilmedi" : string.Join(", ", req.Interests))}");
        if (!string.IsNullOrWhiteSpace(req.Note)) user.AppendLine($"Kullanıcının notu: {req.Note.Trim()}");
        user.AppendLine();
        user.AppendLine(req.Surprise
            ? "SÜRPRİZ MOD: Kullanıcı rastgele bir yer gezmek istiyor. Katalogdan beklemediği ama tarihlere ve bütçeye uyan TEK bir yer seç; tahmin edilebilir ilk akla gelen yerlerden kaçın."
            : $"Kataloğdan bu kullanıcıya en uygun {count} farklı yeri seç ve sırala (en uygun önce).");
        user.AppendLine();
        user.AppendLine("Katalog (yalnızca bu id'lerden seçebilirsin):");
        user.Append(catalog);

        var system = """
            Sen GeziRota adlı bilet ve tatil planlama uygulamasının içine gömülü seyahat asistanısın.
            Görevin, verilen katalogdaki şehirler arasından kullanıcının tarihine, mevsime, bütçesine, ilgi alanlarına
            ve kalkış şehrinden ulaşılabilirliğe göre gezi önerisi seçmek ve her biri için gün gün plan çıkarmaktır.
            Kurallar:
            - Sadece katalogda verilen cityId değerlerini kullan. Doğrudan ulaşımı olmayan yeri seçme.
            - Mevsime dikkat et (ör. kışın kayak, yazın deniz). Bütçe düşükse yakın ve uygun yerleri öne çıkar.
            - "reason" alanında bu yerin NEDEN bu kullanıcıya uygun olduğunu 2-3 cümleyle, samimi bir Türkçe ile anlat.
            - "dailyPlan" gece sayısı + 1 gün kadar olsun (en fazla 7 gün); her gün 2-4 somut aktivite, katalogdaki yerleri kullan.
            - "estimatedDailyCost": ulaşım ve otel hariç kişi başı günlük yeme-içme/giriş harcaması tahmini (TL, tam sayı).
            - Bilet ve otel fiyatı uydurma; onları uygulama kendisi gösterecek.
            Tüm metinler Türkçe olsun.
            """;

        var schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>("""
            {
              "type": "object",
              "additionalProperties": false,
              "required": ["recommendations"],
              "properties": {
                "recommendations": {
                  "type": "array",
                  "items": {
                    "type": "object",
                    "additionalProperties": false,
                    "required": ["cityId", "title", "reason", "highlights", "dailyPlan", "estimatedDailyCost"],
                    "properties": {
                      "cityId": { "type": "integer" },
                      "title": { "type": "string" },
                      "reason": { "type": "string" },
                      "highlights": { "type": "array", "items": { "type": "string" } },
                      "estimatedDailyCost": { "type": "integer" },
                      "dailyPlan": {
                        "type": "array",
                        "items": {
                          "type": "object",
                          "additionalProperties": false,
                          "required": ["day", "title", "activities"],
                          "properties": {
                            "day": { "type": "integer" },
                            "title": { "type": "string" },
                            "activities": { "type": "array", "items": { "type": "string" } }
                          }
                        }
                      }
                    }
                  }
                }
              }
            }
            """)!;

        var response = await client.Beta.Messages.Create(new MessageCreateParams
        {
            Model = Model,
            MaxTokens = 16000,
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            System = system,
            OutputConfig = new BetaOutputConfig
            {
                Effort = Effort.Medium,
                Format = new BetaJsonOutputFormat { Schema = schema },
            },
            Messages = [new BetaUserMessageParam { Content = user.ToString() }],
        }, ct);

        if (response.StopReason?.ToString()?.Contains("refusal", StringComparison.OrdinalIgnoreCase) == true)
            throw new InvalidOperationException("Yapay zekâ bu isteği yanıtlamadı.");

        var json = string.Concat(response.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text));
        var parsed = JsonSerializer.Deserialize<AiResult>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        var result = new List<Recommendation>();
        foreach (var r in parsed?.Recommendations ?? [])
        {
            var city = candidates.FirstOrDefault(c => c.Id == r.CityId);
            if (city == null || result.Any(x => x.CityId == city.Id)) continue;
            result.Add(new Recommendation
            {
                CityId = city.Id, City = city, Title = r.Title, Reason = r.Reason,
                Highlights = r.Highlights ?? [], DailyPlan = r.DailyPlan ?? [],
                EstimatedDailyCost = r.EstimatedDailyCost, Source = "Claude AI"
            });
        }
        return result.Take(count).ToList();
    }

    private class AiResult
    {
        [JsonPropertyName("recommendations")] public List<AiItem>? Recommendations { get; set; }
    }

    private class AiItem
    {
        public int CityId { get; set; }
        public string Title { get; set; } = "";
        public string Reason { get; set; } = "";
        public List<string>? Highlights { get; set; }
        public List<PlanDay>? DailyPlan { get; set; }
        public int EstimatedDailyCost { get; set; }
    }

    // ------------------------------------------------------------------ Sohbet asistanı

    public static string ChatSystemPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine("""
            Sen GeziRota uygulamasının içindeki seyahat asistanısın. Kullanıcıyla Türkçe, samimi ve kısa konuş.
            Gezi fikri, rota, mevsim, bavul listesi, bütçe ve gün gün plan konularında yardımcı ol.
            Uygulamada bilet ve otel satılan şehirler aşağıda. Bir yer önerdiğinde mümkünse bu listeden seç ve
            kullanıcıya bilet/otel için "Keşfet" sekmesini (ya da "Bilet Ara" / "Otel Ara") kullanabileceğini söyle.
            Fiyat ve sefer saati uydurma; onları uygulama gösteriyor.
            Satın alınabilir şehirler:
            """);
        foreach (var c in TravelRepository.Cities)
            sb.AppendLine($"- {c.Display}: {c.Tags} (en iyi: {c.BestSeason})");
        return sb.ToString();
    }

    /// <summary>DevExpress AIChatControl için IChatClient (Claude) – sistem mesajını kendisi ekler.</summary>
    public static IChatClient CreateChatClient() => new ClaudeChatClient(ChatSystemPrompt());

    /// <summary>
    /// Her istekte güncel ayarlardaki anahtarla Claude istemcisi kurar; böylece Ayarlar'da anahtar
    /// değişince sohbet yeniden başlatmadan yeni anahtarı kullanır.
    /// </summary>
    private sealed class ClaudeChatClient(string systemPrompt) : IChatClient
    {
        private static IChatClient Inner() => CreateClient().AsIChatClient(Model);

        public object? GetService(System.Type serviceType, object? serviceKey = null) =>
            serviceType.IsInstanceOfType(this) ? this : null;

        public void Dispose() { }

        private IEnumerable<ChatMessage> WithSystem(IEnumerable<ChatMessage> messages)
        {
            var list = messages.ToList();
            if (!list.Any(m => m.Role == ChatRole.System))
                list.Insert(0, new ChatMessage(ChatRole.System, systemPrompt));
            return list;
        }

        private static ChatOptions Opts(ChatOptions? o)
        {
            o = o?.Clone() ?? new ChatOptions();
            o.MaxOutputTokens ??= 8000;
            return o;
        }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => Inner().GetResponseAsync(WithSystem(messages), Opts(options), cancellationToken);

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => Inner().GetStreamingResponseAsync(WithSystem(messages), Opts(options), cancellationToken);
    }
}
