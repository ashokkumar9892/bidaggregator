using System.Text;
using BidAggregator.Api.Data;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BidAggregator.Api.Services;

public record ReportFiles(byte[] Pdf, byte[] Csv);

public record OutreachRow(string Firm, int TradeId, string Trade, string Certifications, DateOnly CertCheckedOn, DateTime SentAt, DateTime? RemindedAt,
    DateTime? DeliveredAt, DateTime? BouncedAt, Answer? Answer, DateTime? AnsweredAt, bool Late)
{
    public string Remarks => Answer is null && BouncedAt is not null ? "Email returned undeliverable" : Late ? "Answered after the deadline" : "";
}
public record Coverage(string Trade, int Asked, int Bidding, int NotBidding, int NotSure, int NoReply);
public record OutreachReport(Project Project, DateTime PreparedAt, List<OutreachRow> Rows, List<Coverage> Coverage)
{
    public DateOnly? CertCheckedOn => Rows.Count == 0 ? null : Rows.Min(r => r.CertCheckedOn);
    public IEnumerable<(string Title, List<OutreachRow> Rows)> Groups =>
        new (string, Answer?)[] { ("Will bid", Answer.Bidding), ("Declined", Answer.NotBidding), ("Answered: not sure", Answer.NotSure), ("No response", null) }
            .Select(g => (g.Item1, Rows.Where(r => r.Answer == g.Item2).ToList()));
}
public record Bidder(string Trade, string Firm, string? Contact, string? Phone, string? Email, string Certifications, DateTime ConfirmedAt);

public class ReportService(AppDbContext db, AppSettings settings, TimeProvider clock)
{
    private const string Disclaimer =
        "This is a record of contacts made and responses received on the bidders' behalf. It is not by itself a complete good faith effort; " +
        "the bidder's own direct follow-up still counts. Verify each firm's certification with COBID before counting it toward a goal.";
    private const string ListNote =
        "Certified firms that told BidAggregator they are bidding. Firms that are not COBID-certified were not asked. " +
        "Send quotes directly to each other: prices never pass through BidAggregator.";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Only notices that were actually sent count as contacts.</summary>
    public async Task<OutreachReport> BuildOutreachAsync(int projectId, CancellationToken ct = default)
    {
        var project = await db.Projects.AsNoTracking().Include(p => p.Trades).FirstOrDefaultAsync(p => p.Id == projectId, ct) ?? throw new AppException("Project not found.", 404);
        var invitations = await db.Invitations.AsNoTracking().Include(i => i.Trades).ThenInclude(t => t.Trade)
            .Where(i => i.ProjectId == projectId && i.SentAt != null).ToListAsync(ct);
        var rows = invitations.SelectMany(i => i.Trades.Select(t => new OutreachRow(i.FirmName, t.TradeId, t.Trade!.Label, i.Certifications, i.CertCheckedOn,
                i.SentAt!.Value, i.RemindedAt, i.DeliveredAt, i.BouncedAt, t.Answer, t.AnsweredAt, t.AnsweredAt > project.ResponseDeadline)))
            .OrderBy(r => r.Trade, StringComparer.Ordinal).ThenBy(r => r.Firm, StringComparer.OrdinalIgnoreCase).ToList();
        var coverage = project.Trades.OrderBy(t => t.Label, StringComparer.Ordinal).Select(t =>
        {
            var asked = rows.Where(r => r.TradeId == t.Id).ToList();
            int Count(Answer? a) => asked.Count(r => r.Answer == a);
            return new Coverage(t.Label, asked.Count, Count(Answer.Bidding), Count(Answer.NotBidding), Count(Answer.NotSure), Count(null));
        }).ToList();
        return new OutreachReport(project, Now, rows, coverage);
    }

    /// <summary>
    /// Confirmed bidders. With a supplierTradeId it is a supply house's list: that one trade only, without firms that chose not to be shared
    /// with suppliers. Neither kind says anything about general contractors, other answers, or who else ordered.
    /// </summary>
    public Task<List<Bidder>> ListBiddersAsync(int projectId, int? supplierTradeId, CancellationToken ct = default) =>
        db.InvitationTrades.AsNoTracking()
            .Where(t => t.Invitation!.ProjectId == projectId && t.Answer == Answer.Bidding
                        && (supplierTradeId == null || (t.TradeId == supplierTradeId && t.Invitation.ShareWithSuppliers)))
            .OrderBy(t => t.Trade!.Division).ThenBy(t => t.Trade!.Name).ThenBy(t => t.Invitation!.FirmName)
            .Select(t => new Bidder("Div " + t.Trade!.Division + " · " + t.Trade.Name, t.Invitation!.FirmName, t.Invitation.Firm!.ContactName,
                t.Invitation.Firm.PhoneOverride ?? t.Invitation.Firm.Phone, t.Invitation.Firm.EmailOverride ?? t.Invitation.Firm.Email,
                t.Invitation.Certifications, t.AnsweredAt!.Value))
            .ToListAsync(ct);

    public async Task<ReportFiles> CreateAsync(ReportType type, int projectId, int? tradeId, CancellationToken ct = default)
    {
        var report = await BuildOutreachAsync(projectId, ct);
        if (type == ReportType.OutreachRecord) return new ReportFiles(OutreachPdf(report), OutreachCsv(report));
        // A supplier list without a trade would be every trade, so never fall through to that.
        if (type == ReportType.SupplierList && tradeId is null) throw new AppException("A supplier list needs a trade.");
        var bidders = await ListBiddersAsync(projectId, type == ReportType.SupplierList ? tradeId : null, ct);
        return new ReportFiles(BiddersPdf(report.Project, Title(type), bidders), BiddersCsv(report.Project, bidders));
    }

    public static string Title(ReportType type) => type switch
    {
        ReportType.OutreachRecord => "Certified-firm outreach record",
        ReportType.SubList => "Confirmed bidding subs by trade",
        _ => "Supplier list for one trade"
    };
    public static string InvoiceLabel(int number) => $"BA-{number}";

    // ---- Spreadsheets ----

    public static byte[] Csv(IEnumerable<string[]> lines)
    {
        static string Cell(string v)
        {
            // A leading = + - @ would run as a formula when opened in Excel.
            if (v.Length > 0 && "=+-@\t\r".Contains(v[0])) v = "'" + v;
            return $"\"{v.Replace("\"", "\"\"")}\"";
        }
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(string.Concat(lines.Select(l => string.Join(",", l.Select(Cell)) + "\r\n")))];
    }

    private static string Time(DateTime? t) => t is null ? "" : PacificTime.DateAndTime(t.Value);

    private static byte[] OutreachCsv(OutreachReport r) => Csv(
    [
        ["Project", r.Project.Name], ["Prepared", Time(r.PreparedAt)], ["Note", Disclaimer], [],
        ["Result", "Firm", "Trade", "Certifications", "Certification checked", "Notice sent", "Delivered", "Reminder sent", "Answered", "Remarks"],
        .. r.Groups.SelectMany(g => g.Rows.Select(x => new[]
        {
            g.Title, x.Firm, x.Trade, x.Certifications, PacificTime.Date(x.CertCheckedOn), Time(x.SentAt), Time(x.DeliveredAt), Time(x.RemindedAt), Time(x.AnsweredAt), x.Remarks
        }))
    ]);

    private static byte[] BiddersCsv(Project p, List<Bidder> bidders) => Csv(
    [
        ["Project", p.Name], ["Note", ListNote], [],
        ["Trade", "Firm", "Contact", "Phone", "Email", "Certifications", "Confirmed"],
        .. bidders.Select(b => new[] { b.Trade, b.Firm, b.Contact ?? "", b.Phone ?? "", b.Email ?? "", b.Certifications, PacificTime.Date(b.ConfirmedAt) })
    ]);

    // ---- PDFs ----

    private const string Ink = "#1e252d", Muted = "#4d5766", Accent = "#c2410c", Rule = "#dedad2";

    private static byte[] Pdf(string kind, string title, string footer, Action<ColumnDescriptor> content) =>
        Document.Create(d => d.Page(page =>
        {
            page.Size(PageSizes.Letter.Landscape());
            page.Margin(36);
            page.DefaultTextStyle(s => s.FontSize(9.5f).FontColor(Ink));
            page.Content().Column(c =>
            {
                c.Spacing(5);
                c.Item().Text(kind.ToUpperInvariant()).FontSize(9).Bold().FontColor(Accent);
                c.Item().Text(title).FontSize(18).Bold();
                content(c);
            });
            page.Footer().PaddingTop(8).Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(8).FontColor(Muted));
                t.Span($"BidAggregator · {footer} · Page ");
                t.CurrentPageNumber();
                t.Span(" of ");
                t.TotalPages();
            });
        })).GeneratePdf();

    private static void Table(ColumnDescriptor c, float[] widths, string[] head, IEnumerable<string[]> rows) =>
        c.Item().Table(t =>
        {
            t.ColumnsDefinition(d => { foreach (var w in widths) d.RelativeColumn(w); });
            t.Header(h => { foreach (var cell in head) h.Cell().BorderBottom(1).BorderColor(Ink).PaddingVertical(4).PaddingRight(6).Text(cell).Bold().FontColor(Muted); });
            foreach (var cell in rows.SelectMany(r => r)) t.Cell().ShowEntire().BorderBottom(0.5f).BorderColor(Rule).PaddingVertical(4).PaddingRight(6).Text(cell);
        });

    private static void Heading(ColumnDescriptor c, string text) => c.Item().PaddingTop(12).EnsureSpace(70).Text(text).FontSize(13).Bold();
    private static string Day(DateTime? t) => t is null ? "-" : PacificTime.Date(t.Value);

    private static byte[] OutreachPdf(OutreachReport r) => Pdf(Title(ReportType.OutreachRecord), r.Project.Name, "Not by itself a complete good faith effort", c =>
    {
        var p = r.Project;
        string?[] facts = [p.Owner, $"Bids due {Time(p.BidAt)}", p.FundingProgram, p.GoalPercent is { } g ? $"Goal {g:0.##}%" : null];
        c.Item().Text(string.Join(" · ", facts.Where(f => !string.IsNullOrEmpty(f)))).FontColor(Muted);
        c.Item().Text($"Answers were due {Time(p.ResponseDeadline)}. Report prepared {Time(r.PreparedAt)}.").FontColor(Muted);
        if (r.CertCheckedOn is { } day) c.Item().Text($"Certifications checked against COBID {PacificTime.Date(day)}.").FontColor(Muted);
        if (r.PreparedAt < p.ResponseDeadline) c.Item().Text("INTERIM: the response deadline has not passed yet.").Bold().FontColor(Accent);
        c.Item().PaddingTop(4).Text(Disclaimer).Bold();
        Heading(c, "Certified-firm coverage by trade");
        Table(c, [5, 1, 1, 1, 1, 1], ["Trade", "Asked", "Bidding", "Not bidding", "Not sure", "No reply"],
            r.Coverage.Select(x => new[] { x.Trade, $"{x.Asked}", $"{x.Bidding}", $"{x.NotBidding}", $"{x.NotSure}", $"{x.NoReply}" }));
        foreach (var (title, rows) in r.Groups)
        {
            Heading(c, $"{title} ({rows.Count})");
            if (rows.Count == 0) { c.Item().Text("None.").FontColor(Muted); continue; }
            Table(c, [3.2f, 2.8f, 1.7f, 1.4f, 1.4f, 2.4f], ["Firm", "Trade", "Certification", "Notice sent", "Reminder", "Answer"],
                rows.Select(x => new[]
                {
                    x.Firm, x.Trade, x.Certifications, Day(x.SentAt), Day(x.RemindedAt),
                    string.Join(". ", new[] { x.AnsweredAt is null ? "" : Day(x.AnsweredAt), x.Remarks }.Where(s => s.Length > 0)) is { Length: > 0 } a ? a : "-"
                }));
        }
    });

    private byte[] BiddersPdf(Project p, string title, List<Bidder> bidders) => Pdf(title, p.Name, "Verify certifications with COBID", c =>
    {
        c.Item().Text($"{p.Owner} · Bids due {Time(p.BidAt)} · Prepared {Time(Now)}").FontColor(Muted);
        c.Item().PaddingTop(4).Text(ListNote);
        if (bidders.Count == 0) c.Item().PaddingTop(12).Text("No confirmed bidders to list.").FontSize(11).Bold();
        foreach (var trade in bidders.GroupBy(b => b.Trade))
        {
            Heading(c, trade.Key);
            Table(c, [3, 2, 1.7f, 3.2f, 1.6f, 1.4f], ["Subcontractor", "Contact", "Phone", "Email", "Certification", "Confirmed"],
                trade.Select(b => new[] { b.Firm, b.Contact ?? "-", b.Phone ?? "-", b.Email ?? "-", b.Certifications, Day(b.ConfirmedAt) }));
        }
    });

    public byte[] InvoicePdf(int number, DateTime date, PlanRoom room, ReportOrder o, string projectName) => Pdf("Invoice", InvoiceLabel(number), $"Invoice {InvoiceLabel(number)}", c =>
    {
        c.Item().Text($"Date: {Day(date)}").FontColor(Muted);
        c.Item().PaddingTop(10).Text($"From: {settings.SenderAddress}");
        c.Item().Text($"Bill to: {room.Name}").Bold();
        c.Item().Text(room.BillingAddress);
        c.Item().PaddingTop(14);
        Table(c, [3, 4, 2, 1], ["Report", "Project", "Your reference", "Amount"], [[Title(o.ReportType), projectName, o.Reference.Length > 0 ? o.Reference : "-", $"${o.Fee:0.00}"]]);
        c.Item().PaddingTop(12).Text($"Total due: ${o.Fee:0.00}").FontSize(14).Bold();
    });
}
