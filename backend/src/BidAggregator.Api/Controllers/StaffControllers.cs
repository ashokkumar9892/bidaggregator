using System.Text.Json;
using BidAggregator.Api.Data;
using BidAggregator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BidAggregator.Api.Controllers;

public record NewProject(string Name, string Owner, string? County, DateTime BidAt, string? FundingProgram, decimal? GoalPercent, string? EstimateBracket,
    string? PlansUrl, DateTime ResponseDeadline, List<int> TradeIds);

[ApiController, Route("api/admin/projects"), Authorize(Policies.Admin), ValidateCsrf]
public class ProjectsController(AppDbContext db, OutreachService outreach, ReportService reports, CurrentUser current, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await db.Projects.AsNoTracking().OrderByDescending(p => p.BidAt).Select(p => new
    {
        p.Id, p.Name, p.Owner, p.BidAt, p.ResponseDeadline, p.OutreachStartedAt,
        Firms = db.Invitations.Count(i => i.ProjectId == p.Id), Bidding = db.InvitationTrades.Count(t => t.Invitation!.ProjectId == p.Id && t.Answer == Answer.Bidding)
    }).ToListAsync(ct));

    [HttpGet("/api/admin/trades")]
    public async Task<IActionResult> Trades(CancellationToken ct) => Ok((await db.Trades.AsNoTracking().ToListAsync(ct)).OrderBy(t => t.Label).Select(t => new { t.Id, t.Label }));

    /// <summary>Dates arrive as Oregon (Pacific) wall-clock times.</summary>
    [HttpPost]
    public async Task<IActionResult> Create(NewProject r, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var (name, owner, plans) = (Clean(r.Name, 200), Clean(r.Owner, 200), Clean(r.PlansUrl, 1000));
        var (bidAt, deadline) = (PacificTime.ToUtc(r.BidAt), PacificTime.ToUtc(r.ResponseDeadline));
        if (name is null || owner is null) throw new AppException("Enter the project name and its owner.");
        if (deadline <= now) throw new AppException("The response deadline must be in the future.");
        if (deadline > bidAt) throw new AppException("The response deadline must be before the bid opening.");
        if (r.GoalPercent is < 0 or > 100) throw new AppException("The goal must be between 0 and 100 percent.");
        if (plans is not null && !(Uri.TryCreate(plans, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")) throw new AppException("The plans link must start with http:// or https://");
        var trades = await db.Trades.Where(t => r.TradeIds.Contains(t.Id)).ToListAsync(ct);
        if (trades.Count == 0) throw new AppException("Choose at least one trade.");
        var project = new Project
        {
            Name = name, Owner = owner, County = Clean(r.County, 80), BidAt = bidAt, FundingProgram = Clean(r.FundingProgram, 120), GoalPercent = r.GoalPercent,
            EstimateBracket = Clean(r.EstimateBracket, 60), PlansUrl = plans, ResponseDeadline = deadline, CreatedAt = now, Trades = trades
        };
        db.Projects.Add(project);
        db.Audit(now, await current.EmailAsync(), "project.create", detail: new { name });
        await db.SaveChangesAsync(ct);
        return Ok(new { project.Id });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var report = await reports.BuildOutreachAsync(id, ct);
        var p = report.Project;
        var matches = p.OutreachStartedAt is null ? await outreach.MatchAsync(p, ct) : null;
        var invitations = await db.Invitations.AsNoTracking().Include(i => i.Trades).ThenInclude(t => t.Trade).Where(i => i.ProjectId == id).OrderBy(i => i.FirmName).ToListAsync(ct);
        return Ok(new
        {
            p.Id, p.Name, p.Owner, p.County, p.BidAt, p.FundingProgram, p.GoalPercent, p.EstimateBracket, p.PlansUrl, p.ResponseDeadline, p.OutreachStartedAt,
            Trades = p.Trades.OrderBy(t => t.Label).Select(t => new { t.Id, t.Label, Matched = matches?.Count(m => m.TradeIds.Contains(t.Id)) }),
            MatchedWithEmail = matches?.Count(m => m.Firm.BestEmail is not null),
            WithoutEmail = matches?.Where(m => m.Firm.BestEmail is null).Select(m => m.Firm.LegalName),
            report.Coverage,
            Firms = invitations.Select(i => new
            {
                i.Id, i.FirmName, i.Email, i.Certifications, i.SentAt, i.SendError, i.RemindedAt, i.DeliveredAt, i.OpenedAt, i.BouncedAt,
                Trades = i.Trades.OrderBy(t => t.Trade!.Label).Select(t => new { t.Trade!.Label, t.Answer, t.AnsweredAt })
            })
        });
    }

    [HttpPost("{id:int}/start")]
    public async Task<IActionResult> Start(int id, CancellationToken ct) => Ok(new { Firms = await outreach.StartAsync(id, await current.EmailAsync(), ct) });

    /// <summary>An administrator's preview of what would be delivered now.</summary>
    [HttpGet("{id:int}/preview/{type}.{format:regex(^(pdf|csv)$)}")]
    public async Task<IActionResult> Preview(int id, ReportType type, string format, int? tradeId, CancellationToken ct)
    {
        var files = await reports.CreateAsync(type, id, tradeId, ct);
        return format == "pdf" ? File(files.Pdf, "application/pdf", $"preview-{type}.pdf") : File(files.Csv, "text/csv", $"preview-{type}.csv");
    }

    internal static string? Clean(string? s, int max)
    {
        s = s?.Trim();
        if (string.IsNullOrEmpty(s)) return null;
        return s.Length <= max ? s : throw new AppException($"\"{s[..30]}…\" is too long (up to {max} characters).");
    }
}

public record FirmCorrection(string? EmailOverride, string? PhoneOverride);

[ApiController, Route("api/admin/firms"), Authorize(Policies.Admin), ValidateCsrf]
public class FirmsController(AppDbContext db, CobidImporter importer, CurrentUser current, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search(string? q, CancellationToken ct)
    {
        var firms = db.Firms.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) firms = firms.Where(f => f.LegalName.Contains(q.Trim()) || f.CobidId == q.Trim());
        var rows = await firms.OrderBy(f => f.LegalName).Take(100).Select(f => new
        {
            f.Id, f.CobidId, f.LegalName, f.ContactName, f.Email, f.EmailOverride, f.Phone, f.PhoneOverride, f.County, f.OptedOutAt,
            Certifications = f.Certifications.Where(c => c.Active).Select(c => c.Type).ToList()
        }).ToListAsync(ct);
        return Ok(new { Total = await firms.CountAsync(ct), Firms = rows, DirectoryDate = await db.Certifications.MaxAsync(c => (DateOnly?)c.LastCheckedOn, ct) });
    }

    /// <summary>Corrections survive the next import. Empty goes back to the directory's value.</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Correct(int id, FirmCorrection r, CancellationToken ct)
    {
        var firm = await db.Firms.FindAsync([id], ct) ?? throw new AppException("Firm not found.", 404);
        var email = ProjectsController.Clean(r.EmailOverride, 254)?.ToLowerInvariant();
        if (email is not null && !CobidImporter.IsEmail(email)) throw new AppException("Enter a valid email address.");
        (firm.EmailOverride, firm.PhoneOverride) = (email, ProjectsController.Clean(r.PhoneOverride, 50));
        db.Audit(clock.GetUtcNow().UtcDateTime, await current.EmailAsync(), "firm.correct", firmId: id, detail: new { firm.EmailOverride, firm.PhoneOverride });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("import"), RequestSizeLimit(30_000_000)]
    public async Task<IActionResult> Import(IFormFile file, [FromForm] DateOnly checkedOn, [FromForm] bool allowLargeDrop, CancellationToken ct)
    {
        using var reader = new StreamReader(file.OpenReadStream());
        return Ok(await importer.ImportAsync(CobidImporter.Parse(reader), checkedOn, allowLargeDrop, await current.EmailAsync(), ct));
    }
}

public record ReviewRequest(Dictionary<int, Answer> Answers);

[ApiController, Route("api/admin/replies"), Authorize(Policies.Admin), ValidateCsrf]
public class RepliesController(AppDbContext db, ReplyService replies, CurrentUser current) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Queue(CancellationToken ct)
    {
        var queue = await db.Replies.AsNoTracking().Include(r => r.Invitation!.Project).Include(r => r.Invitation!.Trades).ThenInclude(t => t.Trade)
            .Where(r => r.NeedsReview).OrderBy(r => r.ReceivedAt).Take(200).ToListAsync(ct);
        return Ok(queue.Select(r =>
        {
            var ai = r.AiResult is null ? null : JsonSerializer.Deserialize<Dictionary<int, string>>(r.AiResult);
            return new
            {
                r.Id, r.Body, r.Source, r.ReceivedAt, Firm = r.Invitation!.FirmName, Project = r.Invitation.Project!.Name,
                Trades = r.Invitation.Trades.Select(t => new { Id = t.TradeId, t.Trade!.Label, t.Answer, Ai = ai?.GetValueOrDefault(t.TradeId) })
            };
        }));
    }

    [HttpPost("{id:int}")]
    public async Task<IActionResult> Review(int id, ReviewRequest r, CancellationToken ct)
    {
        await replies.ReviewAsync(id, r.Answers, await current.EmailAsync(), ct);
        return NoContent();
    }
}

public record PlanRoomRequest(string Name, string? ContactName, string Email, string BillingAddress, bool IsActive);
public record AccountRequest(string Email);
public record PriceRequest(decimal? Amount);

[ApiController, Route("api/admin"), Authorize(Policies.Admin), ValidateCsrf]
public class BillingController(AppDbContext db, OrderService orders, AccountSetup accounts, CurrentUser current, TimeProvider clock) : ControllerBase
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    [HttpGet("planrooms")]
    public async Task<IActionResult> PlanRooms(CancellationToken ct) => Ok(await db.PlanRooms.AsNoTracking().OrderBy(r => r.Name).Select(r => new
    {
        r.Id, r.Name, r.ContactName, r.Email, r.BillingAddress, r.IsActive, Users = db.Users.Where(u => u.PlanRoomId == r.Id).Select(u => u.Email).ToList()
    }).ToListAsync(ct));

    [HttpPost("planrooms")]
    public Task<IActionResult> AddPlanRoom(PlanRoomRequest r, CancellationToken ct) => SavePlanRoom(null, r, ct);

    [HttpPut("planrooms/{id:int}")]
    public Task<IActionResult> EditPlanRoom(int id, PlanRoomRequest r, CancellationToken ct) => SavePlanRoom(id, r, ct);

    private async Task<IActionResult> SavePlanRoom(int? id, PlanRoomRequest r, CancellationToken ct)
    {
        var (name, email, address) = (ProjectsController.Clean(r.Name, 150), ProjectsController.Clean(r.Email, 254), ProjectsController.Clean(r.BillingAddress, 500));
        if (name is null || address is null || !CobidImporter.IsEmail(email)) throw new AppException("Enter a name, a valid email address and a billing address.");
        var room = id is null ? db.PlanRooms.Add(new PlanRoom { Name = "", Email = "", BillingAddress = "" }).Entity
            : await db.PlanRooms.FindAsync([id], ct) ?? throw new AppException("Plan room not found.", 404);
        (room.Name, room.ContactName, room.Email, room.BillingAddress, room.IsActive) = (name, ProjectsController.Clean(r.ContactName, 150), email!, address, r.IsActive);
        db.Audit(Now, await current.EmailAsync(), "planroom.save", detail: new { id, name, r.IsActive });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new AppException("There is already a plan room with that name.", 409);
        }
        return Ok(new { room.Id });
    }

    /// <summary>Returns a new password to pass on to the plan room. It is shown once.</summary>
    [HttpPost("planrooms/{id:int}/accounts")]
    public async Task<IActionResult> SetAccount(int id, AccountRequest r, CancellationToken ct)
    {
        if (!await db.PlanRooms.AnyAsync(p => p.Id == id, ct)) throw new AppException("Plan room not found.", 404);
        return Ok(new { Password = await accounts.SetPasswordAsync(r.Email, id, await current.EmailAsync()) });
    }

    [HttpGet("prices")]
    public async Task<IActionResult> Prices(CancellationToken ct) =>
        Ok((await db.ReportPrices.AsNoTracking().ToListAsync(ct)).OrderBy(p => p.ReportType).Select(p => new { p.ReportType, Title = ReportService.Title(p.ReportType), p.Amount }));

    [HttpPut("prices/{type}")]
    public async Task<IActionResult> SetPrice(ReportType type, PriceRequest r, CancellationToken ct)
    {
        if (r.Amount is < 0 or > 100_000) throw new AppException("Enter a price such as 25.00.");
        (await db.ReportPrices.SingleAsync(p => p.ReportType == type, ct)).Amount = r.Amount;
        db.Audit(Now, await current.EmailAsync(), "price.set", detail: new { type = type.ToString(), r.Amount });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <param name="month">For monthly invoicing, such as 2027-01.</param>
    [HttpGet("orders")]
    public async Task<IActionResult> Orders(string? month, CancellationToken ct) => Ok(await orders.ListAsync(null, ParseMonth(month), ct));

    [HttpGet("orders.csv")]
    public async Task<IActionResult> OrdersCsv(string? month, CancellationToken ct)
    {
        var rows = await orders.ListAsync(null, ParseMonth(month), ct);
        return File(ReportService.Csv(
        [
            ["Plan room", "Invoice", "Delivered", "Ordered", "Project", "Report", "Trade", "Reference", "Fee", "Status"],
            .. rows.Select(o => new[]
            {
                o.PlanRoom, o.InvoiceNumber is { } n ? ReportService.InvoiceLabel(n) : "", o.DeliveredAt is { } d ? PacificTime.Date(d) : "", PacificTime.Date(o.OrderedAt), o.Project,
                ReportService.Title(o.ReportType), o.Trade ?? "", o.Reference, $"{o.Fee:0.00}", o.CancelledAt is not null ? "Cancelled" : o.DeliveredAt is not null ? "Delivered" : "Open"
            })
        ]), "text/csv", $"orders-{month ?? "all"}.csv");
    }

    private static DateOnly? ParseMonth(string? month) =>
        string.IsNullOrEmpty(month) ? null : DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out var d) ? d : throw new AppException("Enter a month such as 2027-01.");

    [HttpPost("orders/{id:int}/deliver")]
    public async Task<IActionResult> Deliver(int id, CancellationToken ct) => Ok(new { Emailed = await orders.DeliverAsync(id, await current.EmailAsync(), ct) });

    [HttpPost("orders/{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await orders.CancelAsync(id, await current.EmailAsync(), ct);
        return NoContent();
    }
}

public record OrderRequest(int ProjectId, ReportType ReportType, int? TradeId, string? Reference);

/// <summary>Plan room staff. The plan room always comes from the signed-in account, so one can never reach another's orders.</summary>
[ApiController, Route("api/planroom"), Authorize(Policies.PlanRoom), ValidateCsrf]
public class PlanRoomController(AppDbContext db, OrderService orders, CurrentUser current) : ControllerBase
{
    [HttpGet("offers")]
    public async Task<IActionResult> Offers(CancellationToken ct) => Ok(new
    {
        Projects = await orders.ListOffersAsync(ct),
        Reports = (await db.ReportPrices.AsNoTracking().Where(p => p.Amount != null).ToListAsync(ct)).OrderBy(p => p.ReportType).Select(p => new { p.ReportType, Title = ReportService.Title(p.ReportType), p.Amount })
    });

    [HttpPost("orders")]
    public async Task<IActionResult> Place(OrderRequest r, CancellationToken ct) =>
        Ok(new { Id = await orders.PlaceAsync(await current.PlanRoomIdAsync(), r.ProjectId, r.ReportType, r.TradeId, r.Reference, await current.EmailAsync(), ct) });

    [HttpGet("orders")]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await orders.ListAsync(await current.PlanRoomIdAsync(), null, ct));

    [HttpGet("orders/{id:int}/{file}")]
    public async Task<IActionResult> Download(int id, OrderFile file, CancellationToken ct) =>
        await orders.GetFileAsync(await current.PlanRoomIdAsync(), id, file, ct) is { } content
            ? File(content, file == OrderFile.Data ? "text/csv" : "application/pdf", $"order-{id}-{file.ToString().ToLowerInvariant()}.{(file == OrderFile.Data ? "csv" : "pdf")}")
            : NotFound();
}
