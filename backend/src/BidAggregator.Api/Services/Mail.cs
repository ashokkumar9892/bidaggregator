using System.Net;
using System.Text;
using BidAggregator.Api.Data;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace BidAggregator.Api.Services;

public record MailAttachment(string Name, string ContentType, byte[] Content);

public record Mail(string To, string Subject, string Text, string? Html = null)
{
    public string? ReplyTo { get; init; }
    /// <summary>Address that stops future notices with one POST (RFC 8058).</summary>
    public string? UnsubscribeUrl { get; init; }
    /// <summary>Comes back in delivery, bounce and open events.</summary>
    public int? InvitationId { get; init; }
    public IReadOnlyList<MailAttachment> Attachments { get; init; } = [];
}

public interface IMailSender
{
    Task SendAsync(Mail mail, CancellationToken ct);
}

/// <summary>
/// Any SMTP provider (Email__Host, Email__Port, Email__Username, Email__Password, Email__From). The X-PM headers make
/// Postmark report deliveries, bounces and opens; other providers ignore them.
/// </summary>
public class SmtpMailSender(IConfiguration config) : IMailSender
{
    public async Task SendAsync(Mail mail, CancellationToken ct)
    {
        using var smtp = new SmtpClient { Timeout = 20_000 };
        var port = config.GetValue("Email:Port", 587);
        var security = !config.GetValue("Email:RequireTls", true) ? SecureSocketOptions.None
            : port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await smtp.ConnectAsync(config["Email:Host"]!.Trim(), port, security, ct);
        if (!string.IsNullOrWhiteSpace(config["Email:Username"]))
            await smtp.AuthenticateAsync(config["Email:Username"]!.Trim(), config["Email:Password"] ?? "", ct);
        await smtp.SendAsync(new SendRequest(ToMessage(mail, config["Email:From"]!.Trim())), ct);
        await smtp.DisconnectAsync(true, ct);
    }

    public static MimeMessage ToMessage(Mail mail, string from)
    {
        var m = new MimeMessage { Subject = mail.Subject };
        m.From.Add(new MailboxAddress("BidAggregator", from));
        m.To.Add(new MailboxAddress("", mail.To));
        if (mail.ReplyTo is not null) m.ReplyTo.Add(new MailboxAddress("BidAggregator", mail.ReplyTo));
        if (mail.UnsubscribeUrl is not null)
        {
            m.Headers.Add("List-Unsubscribe", $"<{mail.UnsubscribeUrl}>");
            m.Headers.Add("List-Unsubscribe-Post", "List-Unsubscribe=One-Click");
        }
        if (mail.InvitationId is { } id)
        {
            m.Headers.Add("X-PM-Metadata-invitation-id", id.ToString());
            m.Headers.Add("X-PM-TrackOpens", "true");
            // Links must stay exactly as signed.
            m.Headers.Add("X-PM-TrackLinks", "None");
        }
        var body = new BodyBuilder { TextBody = mail.Text, HtmlBody = mail.Html };
        foreach (var a in mail.Attachments) body.Attachments.Add(a.Name, a.Content, ContentType.Parse(a.ContentType));
        m.Body = body.ToMessageBody();
        return m;
    }
}

/// <summary>Development only: saves each message as an .eml file instead of sending it.</summary>
public class FolderMailSender(string folder) : IMailSender
{
    public async Task SendAsync(Mail mail, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        await SmtpMailSender.ToMessage(mail, "notices@bidaggregator.example")
            .WriteToAsync(Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml"), ct);
    }
}

public class NoticeComposer(AppSettings settings, LinkTokens tokens)
{
    public Mail Compose(Invitation i, Project p, IEnumerable<Trade> trades, bool reminder)
    {
        var answer = $"{settings.PublicUrl}/r/{tokens.ForAnswer(i.Id)}";
        var preferences = $"{settings.PublicUrl}/u/{tokens.ForPreferences(i.FirmId)}";
        var replyTo = tokens.ReplyAddress(i.Id);
        (string Label, string Url)[] links = [("Yes, we're bidding", $"{answer}/yes"), ("No", $"{answer}/no"), ("Not sure", $"{answer}/unsure")];
        List<(string Label, string Value)> facts =
        [
            ("Owner", p.Owner), ("Your trades", string.Join("; ", trades.Select(t => t.Label))),
            ("Bids due", PacificTime.DateAndTime(p.BidAt)), ("Please answer by", PacificTime.DateAndTime(p.ResponseDeadline))
        ];
        if (p.PlansUrl is not null) facts.Add(("Plans", p.PlansUrl));
        var why = "BidAggregator is asking certified firms on behalf of contractors bidding this job. Your answer may be included in reports " +
                  "to those contractors and, unless you say otherwise, to supply houses in your trade. Please do not send prices." +
                  (replyTo is null ? "" : " You can also just reply to this email.");
        var footer = $"You received this because your firm is listed in Oregon's COBID directory. Sent by {settings.SenderAddress}.";

        var text = new StringBuilder($"{i.FirmName}: are you bidding {p.Name}?\n\n");
        foreach (var (label, value) in facts) text.Append($"{label}: {value}\n");
        text.Append('\n');
        foreach (var (label, url) in links) text.Append($"{label}: {url}\n");
        text.Append($"\n{why}\n\n{footer}\nChoose trades and areas, or stop these emails: {preferences}\n");

        static string E(string s) => WebUtility.HtmlEncode(s);
        var rows = string.Concat(facts.Select(f =>
            $"<tr><td style=\"padding-right:12px;color:#4d5766;vertical-align:top\">{E(f.Label)}</td><td>" +
            (f.Label == "Plans" ? $"<a href=\"{E(f.Value)}\">{E(f.Value)}</a>" : E(f.Value)) + "</td></tr>"));
        var buttons = string.Concat(links.Select((l, n) =>
            $"<p style=\"margin:12px 0\"><a href=\"{E(l.Url)}\" style=\"display:block;padding:14px;text-align:center;border-radius:8px;text-decoration:none;font-weight:bold;" +
            (n == 0 ? "background:#0f766e;color:#ffffff" : "border:1px solid #1e252d;color:#1e252d") + $"\">{E(l.Label)}</a></p>"));
        var html = $"""
            <!doctype html><html><body style="margin:0;background:#f6f4f0;font-family:Arial,sans-serif;color:#1e252d">
            <div style="max-width:560px;margin:0 auto;padding:24px;background:#ffffff">
            <p>{E(i.FirmName)},</p>
            <h1 style="font-size:22px">Are you bidding {E(p.Name)}?</h1>
            <table style="font-size:15px;line-height:1.6">{rows}</table>
            {buttons}
            <p style="font-size:14px;color:#4d5766">{E(why)}</p>
            <p style="font-size:12px;color:#4d5766">{E(footer)}<br><a href="{E(preferences)}">Choose trades and areas, or stop these emails</a></p>
            </div></body></html>
            """;
        return new Mail(i.Email, $"{(reminder ? "Reminder: are" : "Are")} you bidding {p.Name}?", text.ToString(), html)
        {
            ReplyTo = replyTo, InvitationId = i.Id, UnsubscribeUrl = $"{settings.PublicUrl}/api/u/{tokens.ForPreferences(i.FirmId)}/one-click"
        };
    }
}
