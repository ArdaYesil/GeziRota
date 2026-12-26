using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.AI;

namespace GeziRota.Services;

/// <summary>
/// Gömülü yapay zekânın ortak ayarları (model, istemci) ve DevExpress AI sohbet asistanı.
/// Gezi önerisi için bkz. <see cref="GeminiRecommendationService"/>.
/// </summary>
public static class AiService
{
    public const string Model = "gemini-3.8-flash";
    /// <summary>Asıl model yoğunken kullanılan hızlı model.</summary>
    public const string FastModel = "gemini-3.5-flash-lite";

    /// <summary>Admin anahtar girdiyse onu, yoksa GEMINI_API_KEY ortam değişkenini kullanır.</summary>
    private static string ApiKey => string.IsNullOrWhiteSpace(AppSettings.Current.ApiKey)
        ? Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? ""
        : AppSettings.Current.ApiKey;

    public static bool HasKey => !string.IsNullOrWhiteSpace(ApiKey);

    public static GeminiClient CreateClient() => new(() => ApiKey, Model, FastModel);

    // ------------------------------------------------------------------ Sohbet asistanı

    public static string ChatSystemPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine("""
            Sen BiletRota uygulamasının içindeki seyahat asistanısın. Kullanıcıyla Türkçe, samimi ve kısa konuş.
            Gezi fikri, rota, mevsim, bavul listesi, bütçe ve gün gün plan konularında yardımcı ol.
            Uygulamada bilet ve otel satılan şehirler aşağıda. Bir yer önerdiğinde mümkünse bu listeden seç ve
            kullanıcıya bilet/otel için "Keşfet" sekmesini (ya da "Bilet Ara" / "Otel Ara") kullanabileceğini söyle.
            Fiyat ve sefer saati uydurma; onları uygulama gösteriyor.
            Satın alınabilir şehirler:
            """);
        foreach (var c in AppServices.Cities.All)
            sb.AppendLine($"- {c.Display}: {c.Tags} (en iyi: {c.BestSeason})");
        return sb.ToString();
    }

    /// <summary>DevExpress AIChatControl için IChatClient (Gemini) – sistem mesajını kendisi ekler.</summary>
    public static IChatClient CreateChatClient() => new GeminiChatClient(CreateClient(), ChatSystemPrompt());

    /// <summary>
    /// Gemini'yi DevExpress'in beklediği <see cref="IChatClient"/> arayüzüne uyarlar.
    /// Hata olursa sohbet bozulmasın diye açıklama, cevap balonunda gösterilir.
    /// </summary>
    private sealed class GeminiChatClient(GeminiClient client, string systemPrompt) : IChatClient
    {
        private const int DefaultMaxTokens = 8000;

        public object? GetService(Type serviceType, object? serviceKey = null) =>
            serviceType.IsInstanceOfType(this) ? this : null;

        public void Dispose() { }

        private string SystemText(List<ChatMessage> messages) => string.Join("\n",
            messages.Where(m => m.Role == ChatRole.System).Select(m => m.Text).Prepend(systemPrompt));

        private static List<GeminiMessage> Convert(List<ChatMessage> messages) => messages
            .Where(m => (m.Role == ChatRole.User || m.Role == ChatRole.Assistant) && !string.IsNullOrWhiteSpace(m.Text))
            .Select(m => new GeminiMessage(m.Role == ChatRole.User ? "user" : "model", m.Text))
            .ToList();

        public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            await GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            await using var parts = client.StreamAsync(SystemText(list), Convert(list),
                options?.MaxOutputTokens ?? DefaultMaxTokens, cancellationToken).GetAsyncEnumerator(cancellationToken);
            var id = Guid.NewGuid().ToString("N");
            while (true)
            {
                string? text = null, error = null;
                try { if (await parts.MoveNextAsync()) text = parts.Current; }
                catch (GeminiException ex) { error = ex.Message; }

                if (error != null) text = $"\n\n⚠ {error}" + (!HasKey && AppServices.Admin.IsAdmin ? " API Anahtarları sayfasından ekleyebilirsin." : "");
                if (text == null) yield break;
                yield return new ChatResponseUpdate(ChatRole.Assistant, text) { MessageId = id };
                if (error != null) yield break;
            }
        }
    }
}
