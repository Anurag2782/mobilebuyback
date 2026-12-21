using System.Net;
using System.Net.Mail;
using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace MobileBuyback.Api.Notifications;

public class EmailOptions
{
    public const string SectionName = "Email";
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    /// <summary>The Gmail address that sends the mail.</summary>
    public string User { get; set; } = "";
    /// <summary>A Gmail APP PASSWORD (Google Account → Security → 2-Step Verification → App passwords), never the normal password.</summary>
    public string Password { get; set; } = "";
    public string FromName { get; set; } = "";
    /// <summary>true for Gmail and any real mail server (STARTTLS). Set false only for a local test mailbox such as smtp4dev or Papercut.</summary>
    public bool UseSsl { get; set; } = true;
    /// <summary>Public address of the website, used in links inside emails, e.g. https://buyback.example.com (no trailing slash).</summary>
    public string PublicBaseUrl { get; set; } = "";
    /// <summary>Ready to send: a user and app password, or (local test mailbox) no encryption and any host.</summary>
    public bool IsConfigured => Host.Length > 0 && ((User.Length > 0 && Password.Length > 0) || !UseSsl);
    public string FromAddress => User.Length > 0 ? User : "no-reply@localhost.test";
    public string? Link(string path) => PublicBaseUrl.Length == 0 ? null : PublicBaseUrl.TrimEnd('/') + path;
}

public record EmailSendResult(bool Sent, string? Error);

public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct);
}

/// <summary>Sends through Gmail SMTP (port 587, STARTTLS) with an app password. Uses only the built-in .NET mail client.</summary>
public class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task<EmailSendResult> SendAsync(EmailMessage m, CancellationToken ct)
    {
        var o = options.Value;
        if (!o.IsConfigured) return new EmailSendResult(false, "Email is not set up on the server yet (Email:User and Email:Password, or a local test mailbox with Email:UseSsl=false).");
        try
        {
            using var mail = new MailMessage { From = new MailAddress(o.FromAddress, string.IsNullOrWhiteSpace(o.FromName) ? o.FromAddress : o.FromName), Subject = m.Subject, SubjectEncoding = System.Text.Encoding.UTF8 };
            mail.To.Add(m.To);
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(m.Text, System.Text.Encoding.UTF8, "text/plain"));
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(m.Html, System.Text.Encoding.UTF8, "text/html"));
            using var client = new SmtpClient(o.Host, o.Port) { EnableSsl = o.UseSsl, Timeout = 20_000 };
            if (o.User.Length > 0 && o.Password.Length > 0) client.Credentials = new NetworkCredential(o.User, o.Password);
            await client.SendMailAsync(mail, ct);
            return new EmailSendResult(true, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Email sending failed: {Type}", ex.GetType().Name);   // never log the address or the password
            return new EmailSendResult(false, ex is SmtpException ? "The email server refused the message. Check the Gmail address and app password." : "The email could not be sent.");
        }
    }
}

/// <summary>Emails that need no answer (recovery codes, "request received") are queued, so a slow mail server never slows a customer down.</summary>
public class EmailQueue
{
    private readonly Channel<EmailMessage> channel = Channel.CreateBounded<EmailMessage>(new BoundedChannelOptions(200) { FullMode = BoundedChannelFullMode.DropWrite });
    public void Enqueue(EmailMessage m) => channel.Writer.TryWrite(m);
    public IAsyncEnumerable<EmailMessage> ReadAllAsync(CancellationToken ct) => channel.Reader.ReadAllAsync(ct);
}

public class EmailWorker(EmailQueue queue, IEmailSender sender, ILogger<EmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var m in queue.ReadAllAsync(stoppingToken))
        {
            var r = await sender.SendAsync(m, stoppingToken);
            if (!r.Sent) { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); r = await sender.SendAsync(m, stoppingToken); }   // one retry
            if (!r.Sent) logger.LogWarning("A queued email could not be sent: {Error}", r.Error);
        }
    }
}
