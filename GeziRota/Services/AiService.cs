using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using GeziRota.Models;
using Microsoft.Extensions.AI;

namespace GeziRota.Services;

/// <summary>
/// Gömülü yapay zekânın ortak ayarları (model, istemci) ve DevExpress AI sohbet asistanı.
/// Gezi önerisi için bkz. <see cref="ClaudeRecommendationService"/>.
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
        foreach (var c in AppServices.Cities.All)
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
