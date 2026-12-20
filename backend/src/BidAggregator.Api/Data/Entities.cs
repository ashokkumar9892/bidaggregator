using Microsoft.AspNetCore.Identity;

namespace BidAggregator.Api.Data;

// No entity holds quotes, unit prices or commitments: bid prices never enter the system.
// The only money here is BidAggregator's own fee for a report (ReportPrice, ReportOrder).

public enum CodeSystem { Naics, Nigp }
public enum CertificationType { DBE, ACDBE, MBE, WBE, SDVBE, ESB }
public enum Answer { Bidding, NotBidding, NotSure }
public enum ReplySource { AnswerPage, Email }
public enum ReportType { OutreachRecord, SubList, SupplierList }

/// <summary>Sits below the CSI division: asphalt paving and hydroseeding are both Division 32.</summary>
public class Trade
{
    public int Id { get; set; }
    public required string Division { get; set; }
    public required string Name { get; set; }
    public string Label => $"Div {Division} · {Name}";
}

/// <summary>A directory code that maps to a trade. Firms match by prefix.</summary>
public class TradeCode
{
    public CodeSystem System { get; set; }
    public required string Prefix { get; set; }
    public int TradeId { get; set; }
}

public class Firm
{
    public int Id { get; set; }
    public required string CobidId { get; set; }
    public required string LegalName { get; set; }
    public string? ContactName { get; set; }
    // As imported: refreshed every time.
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? County { get; set; }
    // Manual corrections: never touched by an import, and win over the imported value.
    public string? EmailOverride { get; set; }
    public string? PhoneOverride { get; set; }
    public DateTime? OptedOutAt { get; set; }
    /// <summary>Null means every trade.</summary>
    public List<int>? PreferredTradeIds { get; set; }
    /// <summary>Null means every county.</summary>
    public List<string>? PreferredCounties { get; set; }
    public DateTime LastImportedAt { get; set; }

    public List<Certification> Certifications { get; set; } = [];
    public List<FirmCode> Codes { get; set; } = [];

    public string? BestEmail => EmailOverride ?? Email;
    public string? BestPhone => PhoneOverride ?? Phone;
}

public class Certification
{
    public int FirmId { get; set; }
    public CertificationType Type { get; set; }
    public bool Active { get; set; }
    public DateOnly LastCheckedOn { get; set; }
}

public class FirmCode
{
    public int FirmId { get; set; }
    public CodeSystem System { get; set; }
    public required string Code { get; set; }
}

public class Project
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Owner { get; set; }
    public string? County { get; set; }
    public DateTime BidAt { get; set; }
    public string? FundingProgram { get; set; }
    public decimal? GoalPercent { get; set; }
    public string? EstimateBracket { get; set; }
    public string? PlansUrl { get; set; }
    public DateTime ResponseDeadline { get; set; }
    public DateTime? OutreachStartedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<Trade> Trades { get; set; } = [];
}

/// <summary>
/// One email per firm per project, covering all of its matching trades. Name, address and certifications are
/// frozen here, because the report must show what was true when the notice went out.
/// </summary>
public class Invitation
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public int FirmId { get; set; }
    public Firm? Firm { get; set; }
    public required string FirmName { get; set; }
    public required string Email { get; set; }
    public required string Certifications { get; set; }
    public DateOnly CertCheckedOn { get; set; }
    /// <summary>Set before sending, so two workers never send the same notice. An old claim without SentAt is retried.</summary>
    public DateTime? SendClaimedAt { get; set; }
    public int SendAttempts { get; set; }
    public string? SendError { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime? ReminderClaimedAt { get; set; }
    public DateTime? RemindedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? BouncedAt { get; set; }
    public DateTime? OpenedAt { get; set; }
    /// <summary>The firm's choice. False keeps its name off supply-house lists; contractors still see its answer.</summary>
    public bool ShareWithSuppliers { get; set; } = true;
    public List<InvitationTrade> Trades { get; set; } = [];
}

public class InvitationTrade
{
    public int InvitationId { get; set; }
    public Invitation? Invitation { get; set; }
    public int TradeId { get; set; }
    public Trade? Trade { get; set; }
    /// <summary>Null until the firm answers.</summary>
    public Answer? Answer { get; set; }
    public DateTime? AnsweredAt { get; set; }
}

/// <summary>A free-text answer. Dollar amounts are removed before it is saved.</summary>
public class Reply
{
    public int Id { get; set; }
    public int InvitationId { get; set; }
    public Invitation? Invitation { get; set; }
    public ReplySource Source { get; set; }
    /// <summary>The mail provider's message id, so a repeated webhook is stored once.</summary>
    public string? ExternalId { get; set; }
    public required string Body { get; set; }
    public DateTime ReceivedAt { get; set; }
    public string? AiResult { get; set; }
    public bool NeedsReview { get; set; } = true;
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
}

public class PlanRoom
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string? ContactName { get; set; }
    public required string Email { get; set; }
    public required string BillingAddress { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>No plan room means platform administrator.</summary>
public class AppUser : IdentityUser
{
    public int? PlanRoomId { get; set; }
    public PlanRoom? PlanRoom { get; set; }
}

/// <summary>The same for every plan room. Null means not decided, so the report cannot be ordered yet.</summary>
public class ReportPrice
{
    public ReportType ReportType { get; set; }
    public decimal? Amount { get; set; }
}

public class ReportOrder
{
    public int Id { get; set; }
    public int PlanRoomId { get; set; }
    public PlanRoom? PlanRoom { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public ReportType ReportType { get; set; }
    /// <summary>Set for supplier lists only: they always cover exactly one trade.</summary>
    public int? TradeId { get; set; }
    public Trade? Trade { get; set; }
    public string Reference { get; set; } = "";
    public decimal Fee { get; set; }
    public DateTime OrderedAt { get; set; }
    public required string OrderedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? EmailedAt { get; set; }
    public int? InvoiceNumber { get; set; }
    public ReportOrderFiles? Files { get; set; }
}

/// <summary>The exact files delivered, kept apart so that listing orders does not load them.</summary>
public class ReportOrderFiles
{
    public int OrderId { get; set; }
    public required byte[] ReportPdf { get; set; }
    public required byte[] ReportCsv { get; set; }
    public required byte[] InvoicePdf { get; set; }
}

/// <summary>Append-only: a database trigger rejects changes, because the report's value rests on this history.</summary>
public class AuditEvent
{
    public long Id { get; set; }
    public DateTime At { get; set; }
    public required string Actor { get; set; }
    public required string Action { get; set; }
    public int? ProjectId { get; set; }
    public int? InvitationId { get; set; }
    public int? FirmId { get; set; }
    public string? Detail { get; set; }
}
