using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class AsistanModel(WebSession session) : WebPage(session)
{
    public sealed record ChatLine(string Role, string Text);
    public bool Ready => AiService.HasKey;

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync([FromBody] List<ChatLine>? lines, CancellationToken ct)
    {
        // Son 12 mesaj yeter; ilk mesaj kullanıcıdan olmalı
        var history = (lines ?? []).Where(l => l is { Role: "user" or "model" } && !string.IsNullOrWhiteSpace(l.Text))
            .TakeLast(12).SkipWhile(l => l.Role != "user").Select(l => new GeminiMessage(l.Role, l.Text[..Math.Min(4000, l.Text.Length)])).ToList();
        if (history.Count == 0 || history[^1].Role != "user") return BadRequest();
        try
        {
            var text = await AiService.CreateClient().GenerateAsync(AiService.ChatSystemPrompt(), history, 8000, null, ct);
            return new JsonResult(new { text, html = Ui.ToHtml(text) });
        }
        catch (GeminiException ex) { return new JsonResult(new { error = ex.Message }); }
    }
}
