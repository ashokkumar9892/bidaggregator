using BidAggregator.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace BidAggregator.Api.Services;

public record Match(Firm Firm, List<int> TradeIds);

public class OutreachService(AppDbContext db, IMailSender mail, NoticeComposer composer, TimeProvider clock, ILogger<OutreachService> logger)
{
    private const int MaxAttempts = 5;
    /// <summary>A notice that failed, or whose worker died, is tried again after this long.</summary>
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ReminderWindow = TimeSpan.FromHours(24);
    private static readonly TimeSpan MinimumBeforeReminder = TimeSpan.FromHours(12);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Certified firms registered for the project's trades, less opt-outs and preferences. Some may have no email address.</summary>
    public async Task<List<Match>> MatchAsync(Project project, CancellationToken ct = default)
    {
        var tradeIds = project.Trades.Select(t => t.Id).ToList();
        var codes = await db.TradeCodes.Where(c => tradeIds.Contains(c.TradeId)).ToListAsync(ct);
        var firms = await db.Firms.Include(f => f.Certifications).Include(f => f.Codes).AsSplitQuery()
            .Where(f => f.OptedOutAt == null && f.Certifications.Any(c => c.Active)
                        && f.Codes.Any(fc => db.TradeCodes.Any(tc => tradeIds.Contains(tc.TradeId) && tc.System == fc.System && fc.Code.StartsWith(tc.Prefix))))
            .OrderBy(f => f.LegalName).ToListAsync(ct);
        return firms
            .Where(f => project.County is null || f.PreferredCounties is null || f.PreferredCounties.Contains(project.County, StringComparer.OrdinalIgnoreCase))
            .Select(f => new Match(f, codes
                .Where(c => f.Codes.Any(fc => fc.System == c.System && fc.Code.StartsWith(c.Prefix, StringComparison.Ordinal)))
                .Select(c => c.TradeId).Distinct().Where(id => f.PreferredTradeIds is null || f.PreferredTradeIds.Contains(id)).ToList()))
            .Where(m => m.TradeIds.Count > 0).ToList();
    }

    /// <summary>Records who will be asked. The background worker then sends the notices. Returns the number of firms.</summary>
    public async Task<int> StartAsync(int projectId, string actor, CancellationToken ct = default)
    {
        var now = Now;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var project = await db.Projects.Include(p => p.Trades).FirstOrDefaultAsync(p => p.Id == projectId, ct) ?? throw new AppException("Project not found.", 404);
        if (project.ResponseDeadline <= now) throw new AppException("The response deadline has passed.");
        // Only one request can win this update, so outreach can never start twice.
        if (await db.Projects.Where(p => p.Id == projectId && p.OutreachStartedAt == null).ExecuteUpdateAsync(s => s.SetProperty(p => p.OutreachStartedAt, now), ct) == 0)
            throw new AppException("Outreach has already started for this project.", 409);

        var matches = (await MatchAsync(project, ct)).Where(m => m.Firm.BestEmail is not null).ToList();
        if (matches.Count == 0) throw new AppException("No certified firm with an email address matches these trades.");
        foreach (var (firm, tradeIds) in matches)
        {
            var active = firm.Certifications.Where(c => c.Active).OrderBy(c => c.Type).ToList();
            db.Invitations.Add(new Invitation
            {
                ProjectId = projectId, FirmId = firm.Id, FirmName = firm.LegalName, Email = firm.BestEmail!,
                Certifications = string.Join(", ", active.Select(c => c.Type)), CertCheckedOn = active.Min(c => c.LastCheckedOn),
                Trades = tradeIds.Select(id => new InvitationTrade { TradeId = id }).ToList()
            });
        }
        db.Audit(now, actor, "outreach.start", projectId, detail: new { firms = matches.Count });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return matches.Count;
    }

    /// <summary>Sends notices that have not gone out yet, and due reminders. Run repeatedly by the background worker.</summary>
    public async Task<int> SendDueAsync(CancellationToken ct = default)
    {
        var now = Now;
        var retryBefore = now - RetryAfter;
        var notices = await db.Invitations
            .Where(i => i.SentAt == null && i.SendAttempts < MaxAttempts && (i.SendClaimedAt == null || i.SendClaimedAt < retryBefore)
                        && i.Project!.ResponseDeadline > now && i.Firm!.OptedOutAt == null)
            .OrderBy(i => i.Id).Select(i => i.Id).ToListAsync(ct);
        var sent = 0;
        foreach (var id in notices)
        {
            var claimed = await db.Invitations
                .Where(i => i.Id == id && i.SentAt == null && (i.SendClaimedAt == null || i.SendClaimedAt < retryBefore) && i.Firm!.OptedOutAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.SendClaimedAt, Now).SetProperty(i => i.SendAttempts, i => i.SendAttempts + 1), ct);
            if (claimed == 1 && await SendAsync(id, reminder: false, ct)) sent++;
        }

        // One reminder, in the last day before the deadline, to firms that answered nothing.
        var windowEnd = now + ReminderWindow;
        var sentBefore = now - MinimumBeforeReminder;
        var reminders = db.Invitations.Where(i =>
            i.RemindedAt == null && (i.ReminderClaimedAt == null || i.ReminderClaimedAt < retryBefore) && i.SentAt <= sentBefore && i.BouncedAt == null
            && i.Project!.ResponseDeadline > now && i.Project.ResponseDeadline <= windowEnd && i.Firm!.OptedOutAt == null && i.Trades.All(t => t.Answer == null));
        foreach (var id in await reminders.OrderBy(i => i.Id).Select(i => i.Id).ToListAsync(ct))
        {
            var claimed = await reminders.Where(i => i.Id == id).ExecuteUpdateAsync(s => s.SetProperty(i => i.ReminderClaimedAt, Now), ct);
            if (claimed == 1 && await SendAsync(id, reminder: true, ct)) sent++;
        }
        return sent;
    }

    private async Task<bool> SendAsync(int invitationId, bool reminder, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var i = await db.Invitations.Include(x => x.Project).Include(x => x.Trades).ThenInclude(t => t.Trade).AsSplitQuery().FirstAsync(x => x.Id == invitationId, ct);
        var kind = reminder ? "reminder" : "notice";
        try
        {
            await mail.SendAsync(composer.Compose(i, i.Project!, i.Trades.Select(t => t.Trade!).OrderBy(t => t.Label), reminder), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not send the {Kind} for invitation {InvitationId}", kind, invitationId);
            if (!reminder) i.SendError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
            db.Audit(Now, "system", $"{kind}.failed", i.ProjectId, i.Id, i.FirmId, new { ex.Message });
            await db.SaveChangesAsync(CancellationToken.None);
            return false;
        }
        if (reminder) i.RemindedAt = Now;
        else (i.SentAt, i.SendError) = (Now, null);
        db.Audit(Now, "system", $"{kind}.sent", i.ProjectId, i.Id, i.FirmId, new { i.Email });
        // The message is gone, so record it even if the application is shutting down.
        await db.SaveChangesAsync(CancellationToken.None);
        return true;
    }

    /// <summary>Records a Postmark delivery, open, bounce or spam complaint. A repeated event changes nothing.</summary>
    public async Task RecordMailEventAsync(int invitationId, string recordType, string? bounceType, CancellationToken ct = default)
    {
        var i = await db.Invitations.Include(x => x.Firm).FirstOrDefaultAsync(x => x.Id == invitationId, ct);
        if (i is null) return;
        var now = Now;
        switch (recordType)
        {
            case "Delivery" when i.DeliveredAt is null: i.DeliveredAt = now; break;
            case "Open" when i.OpenedAt is null: i.OpenedAt = now; break;
            // Soft bounces are retried by the provider, so only final ones count.
            case "Bounce" when i.BouncedAt is null && bounceType is "HardBounce" or "BadEmailAddress" or "Blocked" or "ManuallyDeactivated": i.BouncedAt ??= now; break;
            case "SpamComplaint" when i.Firm!.OptedOutAt is null: i.Firm.OptedOutAt = now; break;
            default: return;
        }
        db.Audit(now, "mail-provider", $"mail.{recordType.ToLowerInvariant()}", i.ProjectId, i.Id, i.FirmId);
        await db.SaveChangesAsync(ct);
    }
}

public class OutreachWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<OutreachWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("Outreach:WorkerEnabled", true)) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(config.GetValue("Outreach:IntervalSeconds", 15)));
        try
        {
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var sent = await scope.ServiceProvider.GetRequiredService<OutreachService>().SendDueAsync(ct);
                    if (sent > 0) logger.LogInformation("Sent {Count} notices and reminders", sent);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "The outreach worker failed; it will try again");
                }
            } while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) { /* shutting down */ }
    }
}
