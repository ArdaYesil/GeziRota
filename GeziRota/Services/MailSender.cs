using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text;

namespace GeziRota.Services;

/// <summary>E-postaları, adminin girdiği Gmail hesabı ve uygulama şifresiyle gönderir (SMTP, TLS).</summary>
public sealed class GmailSender(Func<(string Address, string Password)> account,
    string host = "smtp.gmail.com", int port = 587, bool useTls = true) : IMailSender
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public bool IsConfigured => account() is { Address.Length: > 0, Password.Length: > 0 };

    public async Task SendAsync(string to, string subject, string body, string? html = null, CancellationToken ct = default)
    {
        var (address, password) = account();
        if (address.Length == 0 || password.Length == 0) throw new MailSendException("E-posta gönderimi ayarlanmamış.");

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Timeout);
        try
        {
            using var message = new MailMessage(new MailAddress(address, "BiletRota", Encoding.UTF8), new MailAddress(to))
            {
                Subject = subject, Body = body, SubjectEncoding = Encoding.UTF8, BodyEncoding = Encoding.UTF8
            };
            if (html != null) message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, "text/html"));
            using var client = new SmtpClient(host, port) { EnableSsl = useTls, Credentials = new NetworkCredential(address, password) };
            // Bağlantı kurulurken pencere donmasın diye arka planda
            await Task.Run(() => client.SendMailAsync(message, limit.Token), limit.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new MailSendException("E-posta sunucusu yanıt vermedi. Biraz sonra yeniden dene.");
        }
        catch (Exception ex) when (ex is SmtpException or IOException or SocketException or FormatException)
        {
            throw new MailSendException(Explain(ex), ex);
        }
    }

    private static string Explain(Exception ex)
    {
        if (ex is SmtpFailedRecipientException) return "Bu adrese e-posta gönderilemedi. Adresi kontrol et.";
        if (ex.Message.Contains("5.4.5")) return "Bugünkü e-posta sınırı doldu. Yarın yeniden dene.";
        if (ex.Message.Contains("5.7.") || ex.Message.Contains("5.5.1"))
            return "Gmail, gönderen hesabı kabul etmedi. Yönetici, E-posta Ayarları'ndaki adresi ve uygulama şifresini kontrol etmeli.";
        return ex is SmtpException { InnerException: not null } or IOException or SocketException
            ? "E-posta sunucusuna bağlanılamadı. İnternet bağlantını kontrol et."
            : "E-posta gönderilemedi. Biraz sonra yeniden dene.";
    }
}
