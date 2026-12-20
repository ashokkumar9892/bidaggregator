using BidAggregator.Api.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BidAggregator.Api.Services;

/// <summary>What a plan room may know before ordering: the job exists. No counts, no answers, no other plan rooms' orders.</summary>
public record Offer(int Id, string Name, string Owner, DateTime BidAt, DateTime ResponseDeadline, List<OfferTrade> Trades);
public record OfferTrade(int Id, string Label);
public record OrderRow(int Id, string PlanRoom, string Project, DateTime ResponseDeadline, ReportType ReportType, string? Trade, string Reference, decimal Fee,
    DateTime OrderedAt, DateTime? DeliveredAt, DateTime? EmailedAt, DateTime? CancelledAt, int? InvoiceNumber);
public enum OrderFile { Report, Data, Invoice }

public class OrderService(AppDbContext db, ReportService reports, IMailSender mail, AppSettings settings, TimeProvider clock, ILogger<OrderService> logger)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<List<Offer>> ListOffersAsync(CancellationToken ct = default)
    {
        var now = Now;
        var projects = await db.Projects.AsNoTracking().Include(p => p.Trades).Where(p => p.OutreachStartedAt != null && p.BidAt > now).OrderBy(p => p.BidAt).ToListAsync(ct);
        return projects.Select(p => new Offer(p.Id, p.Name, p.Owner, p.BidAt, p.ResponseDeadline,
            p.Trades.OrderBy(t => t.Label, StringComparer.Ordinal).Select(t => new OfferTrade(t.Id, t.Label)).ToList())).ToList();
    }

    /// <param name="planRoomId">Always taken from the signed-in user, never from the request.</param>
    public async Task<int> PlaceAsync(int planRoomId, int projectId, ReportType type, int? tradeId, string? reference, string actor, CancellationToken ct = default)
    {
        var offer = (await ListOffersAsync(ct)).Find(p => p.Id == projectId) ?? throw new AppException("This project is not open for orders.", 404);
        if (type != ReportType.SupplierList) tradeId = null;
        else if (!offer.Trades.Exists(t => t.Id == tradeId)) throw new AppException("Choose a trade for the supplier list.");
        var fee = await db.ReportPrices.Where(p => p.ReportType == type).Select(p => p.Amount).SingleAsync(ct)
                  ?? throw new AppException("This report does not have a price yet. Please contact BidAggregator.");
        reference = (reference ?? "").Trim();
        if (reference.Length > 100) throw new AppException("The reference can be up to 100 characters.");

        var order = new ReportOrder
        {
            PlanRoomId = planRoomId, ProjectId = projectId, ReportType = type, TradeId = tradeId, Reference = reference, Fee = fee, OrderedAt = Now, OrderedBy = actor
        };
        db.ReportOrders.Add(order);
        db.Audit(Now, actor, "order.place", projectId, detail: new { planRoomId, type = type.ToString(), tradeId, fee });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new AppException("You already have this report on order. Add a different reference to order another.", 409);
        }
        return order.Id;
    }

    /// <param name="planRoomId">Null is the platform administrator's view of every plan room.</param>
    /// <param name="month">Pacific calendar month: the invoice month once delivered, the order month before that.</param>
    public async Task<List<OrderRow>> ListAsync(int? planRoomId, DateOnly? month = null, CancellationToken ct = default)
    {
        var orders = db.ReportOrders.AsNoTracking().AsQueryable();
        if (planRoomId is not null) orders = orders.Where(o => o.PlanRoomId == planRoomId);
        if (month is { } m)
        {
            var first = new DateOnly(m.Year, m.Month, 1);
            var (from, to) = (PacificTime.ToUtc(first.ToDateTime(default)), PacificTime.ToUtc(first.AddMonths(1).ToDateTime(default)));
            orders = orders.Where(o => (o.DeliveredAt ?? o.OrderedAt) >= from && (o.DeliveredAt ?? o.OrderedAt) < to);
        }
        return await orders.OrderByDescending(o => o.OrderedAt).Select(o => new OrderRow(o.Id, o.PlanRoom!.Name, o.Project!.Name, o.Project.ResponseDeadline, o.ReportType,
            o.Trade == null ? null : "Div " + o.Trade.Division + " · " + o.Trade.Name, o.Reference, o.Fee, o.OrderedAt, o.DeliveredAt, o.EmailedAt, o.CancelledAt, o.InvoiceNumber)).ToListAsync(ct);
    }

    /// <summary>Null when the order is undelivered, unknown or another plan room's: the caller cannot tell which.</summary>
    public async Task<byte[]?> GetFileAsync(int planRoomId, int orderId, OrderFile file, CancellationToken ct = default)
    {
        var files = await db.ReportOrders.Where(o => o.Id == orderId && o.PlanRoomId == planRoomId && o.DeliveredAt != null).Select(o => o.Files).FirstOrDefaultAsync(ct);
        return file switch { OrderFile.Report => files?.ReportPdf, OrderFile.Data => files?.ReportCsv, _ => files?.InvoicePdf };
    }

    public async Task CancelAsync(int orderId, string actor, CancellationToken ct = default)
    {
        if (await db.ReportOrders.Where(o => o.Id == orderId && o.DeliveredAt == null && o.CancelledAt == null).ExecuteUpdateAsync(s => s.SetProperty(o => o.CancelledAt, Now), ct) == 0)
            throw new AppException("Only an open order can be cancelled.", 409);
        db.Audit(Now, actor, "order.cancel", detail: new { orderId });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Freezes the report and invoice, then emails both. Run it again to resend when only the email failed.</summary>
    /// <returns>Whether the email has gone out.</returns>
    public async Task<bool> DeliverAsync(int orderId, string actor, CancellationToken ct = default)
    {
        var now = Now;
        var o = await db.ReportOrders.AsNoTracking().Include(x => x.Project).Include(x => x.PlanRoom).FirstOrDefaultAsync(x => x.Id == orderId, ct) ?? throw new AppException("Order not found.", 404);
        if (o.CancelledAt is not null) throw new AppException("This order was cancelled.", 409);
        if (o.DeliveredAt is null)
        {
            if (now < o.Project!.ResponseDeadline) throw new AppException($"Answers are still coming in. Deliver after {PacificTime.DateAndTime(o.Project.ResponseDeadline)}.", 409);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // Only one request can win this update, so an order is never invoiced twice.
            if (await db.ReportOrders.Where(x => x.Id == orderId && x.DeliveredAt == null && x.CancelledAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveredAt, now), ct) == 0)
                throw new AppException("This order was just delivered or cancelled.", 409);
            var number = (await db.Database.SqlQueryRaw<int>($"SELECT NEXT VALUE FOR [{AppDbContext.Schema}].[InvoiceNumbers] AS [Value]").ToListAsync(ct))[0];
            var files = await reports.CreateAsync(o.ReportType, o.ProjectId, o.TradeId, ct);
            await db.ReportOrders.Where(x => x.Id == orderId).ExecuteUpdateAsync(s => s.SetProperty(x => x.InvoiceNumber, number), ct);
            db.ReportOrderFiles.Add(new ReportOrderFiles
            {
                OrderId = orderId, ReportPdf = files.Pdf, ReportCsv = files.Csv, InvoicePdf = reports.InvoicePdf(number, now, o.PlanRoom!, o, o.Project.Name)
            });
            db.Audit(now, actor, "order.deliver", o.ProjectId, detail: new { orderId, invoice = number });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        if (o.EmailedAt is not null) return true;

        var saved = await db.ReportOrders.AsNoTracking().Include(x => x.Files).FirstAsync(x => x.Id == orderId, ct);
        var invoice = ReportService.InvoiceLabel(saved.InvoiceNumber!.Value);
        try
        {
            await mail.SendAsync(new Mail(o.PlanRoom!.Email, $"Report and invoice {invoice}: {o.Project!.Name}",
                $"{ReportService.Title(o.ReportType)} for {o.Project.Name} is attached, with invoice {invoice}.\n\nYou can also download both at {settings.PublicUrl}/planroom/orders\n")
            {
                Attachments =
                [
                    new($"{invoice}-report.pdf", "application/pdf", saved.Files!.ReportPdf), new($"{invoice}-report.csv", "text/csv", saved.Files.ReportCsv),
                    new($"{invoice}-invoice.pdf", "application/pdf", saved.Files.InvoicePdf)
                ]
            }, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not email order {OrderId}", orderId);
            return false;
        }
        await db.ReportOrders.Where(x => x.Id == orderId).ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailedAt, Now), CancellationToken.None);
        return true;
    }
}
