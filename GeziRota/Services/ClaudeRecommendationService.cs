using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using GeziRota.Models;
using Microsoft.Extensions.AI;

namespace GeziRota.Services;

/// <summary>
/// Claude ile kişiye özel gezi önerisi: uygulamadaki şehir kataloğunu ve kullanıcının isteğini
/// gönderir, yapılandırılmış (JSON şemalı) cevabı <see cref="Recommendation"/> nesnelerine çevirir.
/// </summary>
public sealed class ClaudeRecommendationService(ICityRepository cities) : RecommendationServiceBase(cities)
{
    public override string Name => "Claude AI";

    public override async Task<List<Recommendation>> RecommendAsync(TripRequest req, CancellationToken ct)
    {
        var candidates = Candidates(req);
        var client = AiService.CreateClient();

        var catalog = new StringBuilder();
        foreach (var c in candidates)
        {
            var km = (int)Cities.Distance(req.Origin, c);
            var ways = new List<string>();
            if (req.Origin.HasAirport && c.HasAirport && km > 250) ways.Add("uçak");
            if (req.Origin.IsDomestic && c.IsDomestic && km < 1600) ways.Add("otobüs");
            if (req.Origin.HasTrain && c.HasTrain && c.IsDomestic) ways.Add("tren");
            catalog.AppendLine($"- id={c.Id} | {c.Name}, {c.Country} | etiketler: {c.Tags} | en iyi sezon: {c.BestSeason} | " +
                               $"~{km} km | ulaşım: {(ways.Count == 0 ? "doğrudan yok" : string.Join("/", ways))} | yerler: {c.Attractions.Replace("|", ", ")}");
        }

        int count = CountFor(req);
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
            Model = AiService.Model,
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
                EstimatedDailyCost = r.EstimatedDailyCost, Source = Name
            });
        }
        return result.Take(count).ToList();
    }

    private sealed class AiResult
    {
        [JsonPropertyName("recommendations")] public List<AiItem>? Recommendations { get; set; }
    }

    private sealed class AiItem
    {
        public int CityId { get; set; }
        public string Title { get; set; } = "";
        public string Reason { get; set; } = "";
        public List<string>? Highlights { get; set; }
        public List<PlanDay>? DailyPlan { get; set; }
        public int EstimatedDailyCost { get; set; }
    }
}
