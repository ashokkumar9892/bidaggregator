using System.Text.Json;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BidAggregator.Api.Data;

/// <summary>
/// Every table, and the migration history, lives in the "bidagg" schema. That lets BidAggregator share the
/// iehappynews database without reading or changing the newspaper's tables, which are in dbo.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityUserContext<AppUser>(options)
{
    public const string Schema = "bidagg";

    public DbSet<Trade> Trades => Set<Trade>();
    public DbSet<TradeCode> TradeCodes => Set<TradeCode>();
    public DbSet<Firm> Firms => Set<Firm>();
    public DbSet<Certification> Certifications => Set<Certification>();
    public DbSet<FirmCode> FirmCodes => Set<FirmCode>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<InvitationTrade> InvitationTrades => Set<InvitationTrade>();
    public DbSet<Reply> Replies => Set<Reply>();
    public DbSet<PlanRoom> PlanRooms => Set<PlanRoom>();
    public DbSet<ReportPrice> ReportPrices => Set<ReportPrice>();
    public DbSet<ReportOrder> ReportOrders => Set<ReportOrder>();
    public DbSet<ReportOrderFiles> ReportOrderFiles => Set<ReportOrderFiles>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public void Audit(DateTime at, string actor, string action, int? projectId = null, int? invitationId = null, int? firmId = null, object? detail = null) =>
        AuditEvents.Add(new AuditEvent
        {
            At = at, Actor = actor, Action = action, ProjectId = projectId, InvitationId = invitationId, FirmId = firmId,
            Detail = detail is null ? null : JsonSerializer.Serialize(detail)
        });

    /// <summary>All times are UTC.</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<DateTime>().HaveConversion<UtcConverter>();
        b.Properties<CodeSystem>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<CertificationType>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<Answer>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<ReplySource>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<ReportType>().HaveConversion<string>().HaveMaxLength(20);
    }

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        base.OnModelCreating(b);
        b.HasSequence<int>("InvoiceNumbers").StartsAt(1001);

        b.Entity<AppUser>().HasOne(x => x.PlanRoom).WithMany().HasForeignKey(x => x.PlanRoomId);

        b.Entity<Trade>(e =>
        {
            e.Ignore(x => x.Label);
            e.Property(x => x.Division).HasMaxLength(2).IsFixedLength();
            e.Property(x => x.Name).HasMaxLength(80);
            e.HasData(TradeCatalog.Trades);
        });
        b.Entity<TradeCode>(e =>
        {
            e.HasKey(x => new { x.System, x.Prefix, x.TradeId });
            e.Property(x => x.Prefix).HasMaxLength(10);
            e.HasOne<Trade>().WithMany().HasForeignKey(x => x.TradeId);
            e.HasData(TradeCatalog.Codes);
        });

        b.Entity<Firm>(e =>
        {
            e.Ignore(x => x.BestEmail);
            e.Ignore(x => x.BestPhone);
            e.Property(x => x.CobidId).HasMaxLength(40);
            e.HasIndex(x => x.CobidId).IsUnique();
            e.Property(x => x.LegalName).HasMaxLength(200);
            e.Property(x => x.ContactName).HasMaxLength(150);
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.EmailOverride).HasMaxLength(254);
            e.Property(x => x.Phone).HasMaxLength(50);
            e.Property(x => x.PhoneOverride).HasMaxLength(50);
            e.Property(x => x.County).HasMaxLength(80);
        });
        b.Entity<Certification>(e =>
        {
            e.HasKey(x => new { x.FirmId, x.Type });
            e.HasOne<Firm>().WithMany(x => x.Certifications).HasForeignKey(x => x.FirmId);
        });
        b.Entity<FirmCode>(e =>
        {
            e.HasKey(x => new { x.FirmId, x.System, x.Code });
            e.Property(x => x.Code).HasMaxLength(10);
            e.HasIndex(x => new { x.System, x.Code });
            e.HasOne<Firm>().WithMany(x => x.Codes).HasForeignKey(x => x.FirmId);
        });

        b.Entity<Project>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Owner).HasMaxLength(200);
            e.Property(x => x.County).HasMaxLength(80);
            e.Property(x => x.FundingProgram).HasMaxLength(120);
            e.Property(x => x.GoalPercent).HasPrecision(5, 2);
            e.Property(x => x.EstimateBracket).HasMaxLength(60);
            e.Property(x => x.PlansUrl).HasMaxLength(1000);
            e.HasMany(x => x.Trades).WithMany().UsingEntity("ProjectTrades");
        });
        b.Entity<Invitation>(e =>
        {
            e.HasIndex(x => new { x.ProjectId, x.FirmId }).IsUnique();
            e.Property(x => x.FirmName).HasMaxLength(200);
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.Certifications).HasMaxLength(100);
            e.Property(x => x.SendError).HasMaxLength(500);
        });
        b.Entity<InvitationTrade>(e =>
        {
            e.HasKey(x => new { x.InvitationId, x.TradeId });
            e.HasOne(x => x.Invitation).WithMany(x => x.Trades).HasForeignKey(x => x.InvitationId);
            e.ToTable(t => t.HasCheckConstraint("CK_InvitationTrades_Answer",
                "([Answer] IS NULL AND [AnsweredAt] IS NULL) OR ([Answer] IS NOT NULL AND [AnsweredAt] IS NOT NULL)"));
        });
        b.Entity<Reply>(e =>
        {
            e.Property(x => x.ExternalId).HasMaxLength(100);
            e.HasIndex(x => x.ExternalId).IsUnique().HasFilter("[ExternalId] IS NOT NULL");
            e.HasIndex(x => x.ReceivedAt).HasFilter("[NeedsReview] = 1");
            e.Property(x => x.Body).HasMaxLength(4000);
            e.Property(x => x.ReviewedBy).HasMaxLength(256);
        });

        b.Entity<PlanRoom>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150);
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.ContactName).HasMaxLength(150);
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.BillingAddress).HasMaxLength(500);
        });
        b.Entity<ReportPrice>(e =>
        {
            e.HasKey(x => x.ReportType);
            e.Property(x => x.Amount).HasPrecision(9, 2);
            e.HasData(
                new ReportPrice { ReportType = ReportType.OutreachRecord, Amount = 25m },
                new ReportPrice { ReportType = ReportType.SubList },
                new ReportPrice { ReportType = ReportType.SupplierList });
        });
        b.Entity<ReportOrder>(e =>
        {
            e.Property(x => x.Reference).HasMaxLength(100);
            e.Property(x => x.OrderedBy).HasMaxLength(256);
            e.Property(x => x.Fee).HasPrecision(9, 2);
            e.HasIndex(x => x.InvoiceNumber).IsUnique().HasFilter("[InvoiceNumber] IS NOT NULL");
            // Stops a double click from ordering, and being billed, twice.
            e.HasIndex(x => new { x.PlanRoomId, x.ProjectId, x.ReportType, x.TradeId, x.Reference }).IsUnique()
                .HasFilter("[DeliveredAt] IS NULL AND [CancelledAt] IS NULL").HasDatabaseName("UX_ReportOrders_Open");
            e.ToTable(t => t.HasCheckConstraint("CK_ReportOrders_Trade",
                "([ReportType] = 'SupplierList' AND [TradeId] IS NOT NULL) OR ([ReportType] <> 'SupplierList' AND [TradeId] IS NULL)"));
        });
        b.Entity<ReportOrderFiles>(e =>
        {
            e.HasKey(x => x.OrderId);
            e.HasOne<ReportOrder>().WithOne(x => x.Files).HasForeignKey<ReportOrderFiles>(x => x.OrderId);
        });

        b.Entity<AuditEvent>(e =>
        {
            e.Property(x => x.Actor).HasMaxLength(256);
            e.Property(x => x.Action).HasMaxLength(60);
            e.HasIndex(x => new { x.ProjectId, x.At });
            e.ToTable(t => t.HasTrigger("TR_AuditEvents_AppendOnly"));
        });

        // Nothing is deleted through a relationship: outreach history must survive.
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}

public static class TradeCatalog
{
    public static readonly Trade[] Trades =
    [
        new() { Id = 1, Division = "03", Name = "Concrete" },
        new() { Id = 2, Division = "07", Name = "Roofing" },
        new() { Id = 3, Division = "09", Name = "Painting / striping" },
        new() { Id = 4, Division = "22", Name = "Plumbing" },
        new() { Id = 5, Division = "23", Name = "HVAC" },
        new() { Id = 6, Division = "26", Name = "Electrical" },
        new() { Id = 7, Division = "31", Name = "Earthwork / site preparation" },
        new() { Id = 8, Division = "32", Name = "Asphalt paving" },
        new() { Id = 9, Division = "32", Name = "Hydroseeding / landscaping" }
    ];

    /// <summary>
    /// Starting map, NAICS 2022: to be reviewed by someone in the trade. 238220 covers both plumbing and HVAC, and
    /// 237310 covers all highway work, so those ask more firms than strictly needed.
    /// </summary>
    public static readonly TradeCode[] Codes =
    [
        Naics("238110", 1), Naics("238160", 2), Naics("238320", 3), Naics("238220", 4), Naics("238220", 5),
        Naics("238210", 6), Naics("238910", 7), Naics("237310", 8), Naics("561730", 9)
    ];

    private static TradeCode Naics(string prefix, int tradeId) => new() { System = CodeSystem.Naics, Prefix = prefix, TradeId = tradeId };
}
