using System.Globalization;
using System.Net.Mail;
using System.Text.RegularExpressions;
using BidAggregator.Api.Data;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.EntityFrameworkCore;

namespace BidAggregator.Api.Services;

public record FirmRecord(string CobidId, string LegalName)
{
    public string? ContactName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? County { get; set; }
    public HashSet<CertificationType> Certifications { get; } = [];
    public HashSet<(CodeSystem System, string Code)> Codes { get; } = [];
}

public record ParsedDirectory(List<FirmRecord> Firms, List<string> Warnings);
public record ImportResult(int Firms, int LostCertification, List<string> Warnings);

public partial class CobidImporter(AppDbContext db, TimeProvider clock)
{
    // We have not seen a real COBID export yet, so headers are matched loosely. Extend these when one arrives.
    private static readonly string[] IdNames = ["or cert id", "cert id", "certification id", "certification number", "or certification identification number"];
    private static readonly string[] NameNames = ["business name", "company name", "legal name", "firm name", "vendor name"];
    private static readonly string[] ContactNames = ["contact name", "owner name", "contact", "owner"];
    private static readonly string[] EmailNames = ["email", "e-mail", "email address", "business email"];
    private static readonly string[] PhoneNames = ["phone", "phone number", "telephone", "business phone"];
    private static readonly string[] CountyNames = ["county"];
    private static readonly string[] CertNames = ["certifications", "certification type", "certification types", "certification"];
    private static readonly string[] NaicsNames = ["naics", "naics code", "naics codes"];
    private static readonly string[] NigpNames = ["nigp", "nigp code", "nigp codes"];

    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"^\d{2,10}")] private static partial Regex LeadingCode();

    public static bool IsEmail(string? s) => s is { Length: > 3 and <= 254 } && MailAddress.TryCreate(s, out var a) && a.Address == s && a.Host.Contains('.');

    public static ParsedDirectory Parse(TextReader reader)
    {
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture) { TrimOptions = TrimOptions.Trim, MissingFieldFound = null, BadDataFound = null });
        if (!csv.Read() || !csv.ReadHeader()) throw new AppException("The file is empty.");
        var header = csv.HeaderRecord!.Select(h => Spaces().Replace(h.Trim('\uFEFF', ' ').ToLowerInvariant(), " ")).ToArray();
        int Find(string[] names) => Array.FindIndex(header, names.Contains);
        int Need(string[] names) => Find(names) is >= 0 and var i ? i : throw new AppException($"The file has no \"{names[0]}\" column. It has: {string.Join(", ", header)}");

        int id = Need(IdNames), name = Need(NameNames), email = Need(EmailNames), certs = Need(CertNames);
        int contact = Find(ContactNames), phone = Find(PhoneNames), county = Find(CountyNames), naics = Find(NaicsNames), nigp = Find(NigpNames);
        if (naics < 0 && nigp < 0) throw new AppException("The file has no NAICS or NIGP column, so firms cannot be matched to trades.");

        var warnings = new List<string>();
        var firms = new Dictionary<string, FirmRecord>(StringComparer.OrdinalIgnoreCase);
        while (csv.Read())
        {
            string? Get(int column) => column >= 0 && csv.GetField(column) is { Length: > 0 } v ? v : null;
            var row = csv.Parser.Row;
            if (Get(id) is not { } cobidId || Get(name) is not { } legalName)
            {
                warnings.Add($"Row {row}: skipped, no certification ID or business name.");
                continue;
            }
            // Some exports have one row per certification, so rows for the same firm are merged.
            if (!firms.TryGetValue(cobidId, out var f)) firms[cobidId] = f = new FirmRecord(cobidId, legalName);
            f.ContactName ??= Get(contact);
            f.Phone ??= Get(phone);
            f.County ??= Get(county);
            var address = Get(email)?.ToLowerInvariant();
            if (IsEmail(address)) f.Email ??= address;
            else if (address is not null) warnings.Add($"Row {row}: {legalName} has an unusable email address.");

            foreach (var raw in (Get(certs) ?? "").Split([',', ';', '|', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                // COBID's own reports call the service-disabled veteran certification "VBE".
                var code = raw.ToUpperInvariant() is "VBE" or "SDVOB" ? "SDVBE" : raw.ToUpperInvariant();
                if (!code.All(char.IsDigit) && Enum.TryParse<CertificationType>(code, out var type)) f.Certifications.Add(type);
                else warnings.Add($"Row {row}: unknown certification \"{raw}\".");
            }
            foreach (var (system, column) in new[] { (CodeSystem.Naics, naics), (CodeSystem.Nigp, nigp) })
                foreach (var part in (Get(column) ?? "").Split([',', ';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    if (LeadingCode().Match(part) is { Success: true } m) f.Codes.Add((system, m.Value));
        }
        return new ParsedDirectory([.. firms.Values], warnings);
    }

    /// <summary>Treats the file as the complete directory: a firm that is missing from it loses its active certifications.</summary>
    /// <param name="checkedOn">The day the directory was exported. Printed on reports as the certification check date.</param>
    public async Task<ImportResult> ImportAsync(ParsedDirectory directory, DateOnly checkedOn, bool allowLargeDrop, string actor, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (directory.Firms.Count == 0) throw new AppException("The file has no firms.");
        if (checkedOn > DateOnly.FromDateTime(PacificTime.FromUtc(now))) throw new AppException("The directory date cannot be in the future.");

        var existing = await db.Firms.Include(f => f.Certifications).Include(f => f.Codes).AsSplitQuery()
            .ToDictionaryAsync(f => f.CobidId, StringComparer.OrdinalIgnoreCase, ct);
        var certified = directory.Firms.Where(f => f.Certifications.Count > 0).Select(f => f.CobidId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var before = existing.Values.Where(f => f.Certifications.Any(c => c.Active)).ToList();
        var lost = before.Count(f => !certified.Contains(f.CobidId));
        if (!allowLargeDrop && lost > before.Count * 0.2)
            throw new AppException($"This file would end certification for {lost} of {before.Count} firms, so it may be incomplete. If it is right, import it again with \"Allow a large drop\" ticked.");

        foreach (var c in before.SelectMany(f => f.Certifications)) c.Active = false;
        foreach (var r in directory.Firms)
        {
            if (!existing.TryGetValue(r.CobidId, out var f)) db.Firms.Add(f = new Firm { CobidId = Cut(r.CobidId, 40)!, LegalName = "" });
            f.LegalName = Cut(r.LegalName, 200)!;
            f.ContactName = Cut(r.ContactName, 150);
            f.Email = r.Email;
            f.Phone = Cut(r.Phone, 50);
            f.County = Cut(r.County, 80);
            f.LastImportedAt = now;
            foreach (var type in r.Certifications)
            {
                var c = f.Certifications.Find(x => x.Type == type);
                if (c is null) f.Certifications.Add(c = new Certification { Type = type });
                c.Active = true;
                c.LastCheckedOn = checkedOn;
            }
            db.FirmCodes.RemoveRange(f.Codes.Where(c => !r.Codes.Contains((c.System, c.Code))).ToList());
            foreach (var (system, code) in r.Codes)
                if (!f.Codes.Exists(c => c.System == system && c.Code == code)) f.Codes.Add(new FirmCode { System = system, Code = code });
        }
        db.Audit(now, actor, "cobid.import", detail: new { firms = directory.Firms.Count, lost, checkedOn });
        await db.SaveChangesAsync(ct);
        return new ImportResult(directory.Firms.Count, lost, directory.Warnings);
    }

    private static string? Cut(string? s, int length) => s is { } v && v.Length > length ? v[..length] : s;
}
