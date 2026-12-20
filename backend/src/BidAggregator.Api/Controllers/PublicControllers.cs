using System.Text;
using System.Text.Json;
using BidAggregator.Api.Data;
using BidAggregator.Api.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace BidAggregator.Api.Controllers;

public record LoginRequest(string Email, string Password);

[ApiController, Route("api/auth"), AllowAnonymous]
public class AuthController(SignInManager<AppUser> signIn, CurrentUser current, IAntiforgery antiforgery) : ControllerBase
{
    /// <summary>The website calls this before its first change, and again after signing in or out.</summary>
    [HttpGet("csrf")]
    public IActionResult Csrf()
    {
        Response.Cookies.Append("XSRF-TOKEN", antiforgery.GetAndStoreTokens(HttpContext).RequestToken!,
            new CookieOptions { HttpOnly = false, Secure = Request.IsHttps, SameSite = SameSiteMode.Strict, Path = "/" });
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me() =>
        await current.GetAsync() is { } u ? Ok(new { u.Email, PlanRoom = u.PlanRoom?.Name, IsAdmin = u.PlanRoomId is null }) : Unauthorized();

    [HttpPost("login"), ValidateCsrf, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest r)
    {
        var result = await signIn.PasswordSignInAsync(r.Email.Trim(), r.Password, isPersistent: false, lockoutOnFailure: true);
        return result.Succeeded ? NoContent() : Problem(statusCode: 400, title: "The email address or password is not right. After several tries the account locks for 15 minutes.");
    }

    [HttpPost("logout"), ValidateCsrf]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }
}

public record AnswerRequest(Dictionary<int, Answer> Answers, bool ShareWithSuppliers, string? Comment);
public record PreferencesRequest(bool OptOut, List<int>? TradeIds, List<string>? Counties);

/// <summary>For firms answering a notice. No account: the signed link is the permission, and it reaches only that firm's own notice.</summary>
[ApiController, Route("api"), AllowAnonymous, EnableRateLimiting("public")]
public class FirmController(AnswerService answers, LinkTokens tokens, AppDbContext db, TimeProvider clock) : ControllerBase
{
    private IActionResult BadLink() => Problem(statusCode: 404, title: "This link is not valid or has expired.");

    /// <summary>Never records anything: mail scanners open links on their own, and that must not count as an answer.</summary>
    [HttpGet("r/{token}")]
    public async Task<IActionResult> Get(string token, CancellationToken ct) => await answers.GetAsync(token, ct) is { } page ? Ok(page) : BadLink();

    [HttpPost("r/{token}")]
    public async Task<IActionResult> Post(string token, AnswerRequest r, CancellationToken ct) =>
        await answers.RecordAsync(token, r.Answers, r.ShareWithSuppliers, r.Comment, ct) ? NoContent() : BadLink();

    [HttpGet("u/{token}")]
    public async Task<IActionResult> Preferences(string token, CancellationToken ct)
    {
        if (tokens.ReadPreferences(token) is not { } id || await db.Firms.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, ct) is not { } firm) return BadLink();
        var trades = await db.Trades.AsNoTracking().ToListAsync(ct);
        return Ok(new { firm.LegalName, OptedOut = firm.OptedOutAt is not null, firm.PreferredTradeIds, firm.PreferredCounties, Trades = trades.OrderBy(t => t.Label).Select(t => new { t.Id, t.Label }) });
    }

    [HttpPost("u/{token}")]
    public async Task<IActionResult> SavePreferences(string token, PreferencesRequest r, CancellationToken ct)
    {
        if (tokens.ReadPreferences(token) is not { } id || await db.Firms.FirstOrDefaultAsync(f => f.Id == id, ct) is not { } firm) return BadLink();
        var now = clock.GetUtcNow().UtcDateTime;
        if (r.OptOut) firm.OptedOutAt ??= now;
        else
        {
            var known = await db.Trades.Select(t => t.Id).ToListAsync(ct);
            var trades = r.TradeIds?.Where(known.Contains).Distinct().ToList();
            if (trades is { Count: 0 }) throw new AppException("Choose at least one trade, or stop all emails.");
            firm.OptedOutAt = null;
            firm.PreferredTradeIds = trades is null || trades.Count == known.Count ? null : trades;
            var counties = r.Counties?.Select(c => c.Trim()).Where(c => c.Length is > 0 and <= 80).Distinct(StringComparer.OrdinalIgnoreCase).Take(40).ToList();
            firm.PreferredCounties = counties is { Count: > 0 } ? counties : null;
        }
        db.Audit(now, "firm", r.OptOut ? "firm.opt_out" : "firm.preferences", firmId: id, detail: new { firm.PreferredTradeIds, firm.PreferredCounties });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Called by the mail app's own unsubscribe button (RFC 8058).</summary>
    [HttpPost("u/{token}/one-click")]
    public Task<IActionResult> OneClick(string token, CancellationToken ct) => SavePreferences(token, new PreferencesRequest(true, null, null), ct);
}

/// <summary>Postmark's delivery, bounce, open and inbound-email webhooks. Basic auth, any user name, password App:WebhookPassword.</summary>
[ApiController, Route("api/webhooks/postmark"), AllowAnonymous]
public class MailWebhookController(AppSettings settings, LinkTokens tokens, OutreachService outreach, ReplyService replies) : ControllerBase
{
    [HttpPost, RequestSizeLimit(40_000_000)]
    public async Task<IActionResult> Post([FromBody] JsonElement e, CancellationToken ct)
    {
        if (!Authorized()) return Unauthorized();
        string? Text(string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        if (Text("RecordType") is { } type)
        {
            if (e.TryGetProperty("Metadata", out var m) && m.ValueKind == JsonValueKind.Object && m.TryGetProperty("invitation-id", out var id) && int.TryParse(id.ToString(), out var invitationId))
                await outreach.RecordMailEventAsync(invitationId, type, Text("Type"), ct);
        }
        else if (Text("MailboxHash") is { Length: > 0 } hash && tokens.ReadReply(hash) is { } invitationId)
        {
            var body = Text("StrippedTextReply") is { Length: > 0 } reply ? reply : Text("TextBody") ?? "";
            await replies.ReceiveAsync(invitationId, ReplySource.Email, body, Text("MessageID"), ct);
        }
        return Ok();
    }

    private bool Authorized()
    {
        if (settings.WebhookPassword is null || !Request.Headers.Authorization.ToString().StartsWith("Basic ", StringComparison.OrdinalIgnoreCase)) return false;
        Span<byte> buffer = new byte[1024];
        if (!Convert.TryFromBase64String(Request.Headers.Authorization.ToString()[6..].Trim(), buffer, out var length)) return false;
        var credentials = Encoding.UTF8.GetString(buffer[..length]);
        return LinkTokens.Same(credentials[(credentials.IndexOf(':') + 1)..], settings.WebhookPassword);
    }
}
