using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace BidAggregator.Api.Services;

/// <summary>An expected problem, with a message that is safe and useful to show.</summary>
public class AppException(string message, int statusCode = 400) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public class AppSettings(IConfiguration config)
{
    /// <summary>Public website address, without a trailing slash. Used in every link we email.</summary>
    public string PublicUrl { get; } = Require(config, "App:PublicUrl").TrimEnd('/');
    /// <summary>Signs answer links. Changing it breaks the links already sent.</summary>
    public string Secret { get; } = Require(config, "App:Secret", 32);
    /// <summary>Who the notices come from, with a postal address. Printed in every notice and invoice.</summary>
    public string SenderAddress { get; } = Require(config, "App:SenderAddress");
    /// <summary>Optional mailbox whose plus-addresses reach the inbound webhook. Without it, notices do not invite email replies.</summary>
    public string? InboundAddress { get; } = config["App:InboundAddress"] is { Length: > 0 } a ? a : null;
    /// <summary>Without it the mail webhook is switched off.</summary>
    public string? WebhookPassword { get; } = config["App:WebhookPassword"] is { Length: > 0 } p ? p : null;

    private static string Require(IConfiguration config, string key, int minLength = 1) =>
        config[key] is { } v && v.Length >= minLength ? v
            : throw new InvalidOperationException($"{key} must be configured" + (minLength > 1 ? $" with at least {minLength} characters." : "."));
}

/// <summary>Links that identify one invitation or one firm without a login and without personal data in the address.</summary>
public class LinkTokens(AppSettings settings)
{
    public string ForAnswer(int invitationId) => Make("answer", invitationId);
    public string ForPreferences(int firmId) => Make("preferences", firmId);
    public int? ReadAnswer(string token) => Read("answer", token);
    public int? ReadPreferences(string token) => Read("preferences", token);

    /// <summary>The plus-address a firm's email reply goes to. Lowercase, because mail systems may change the case.</summary>
    public string? ReplyAddress(int invitationId) =>
        settings.InboundAddress?.Split('@') is [var local, var domain] ? $"{local}+{Make("reply", invitationId)}@{domain}" : null;
    public int? ReadReply(string mailboxHash) => Read("reply", mailboxHash.ToLowerInvariant());

    /// <summary>The purpose is signed too, so one kind of link can never be used as another.</summary>
    private string Make(string purpose, int id) => $"{id}-{Sign(purpose, id)}";

    private int? Read(string purpose, string token)
    {
        var dash = token.IndexOf('-');
        if (dash < 1 || !int.TryParse(token.AsSpan(0, dash), NumberStyles.None, CultureInfo.InvariantCulture, out var id)) return null;
        return Same(token[(dash + 1)..], Sign(purpose, id)) ? id : null;
    }

    private string Sign(string purpose, int id) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(settings.Secret), Encoding.UTF8.GetBytes($"{purpose}:{id}"))[..16]);

    /// <summary>Constant-time comparison.</summary>
    public static bool Same(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}

/// <summary>Projects are in Oregon, so dates are shown and entered in Pacific time and stored in UTC.</summary>
public static class PacificTime
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");

    public static DateTime FromUtc(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);

    public static DateTime ToUtc(DateTime local)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (Zone.IsInvalidTime(local)) throw new AppException("That time does not exist, because the clocks change that night.");
        return TimeZoneInfo.ConvertTimeToUtc(local, Zone);
    }

    public static string Date(DateTime utc) => FromUtc(utc).ToString("MMM d, yyyy", Us);
    public static string Date(DateOnly day) => day.ToString("MMM d, yyyy", Us);
    public static string DateAndTime(DateTime utc) => FromUtc(utc).ToString("MMM d, yyyy h:mm tt", Us) + " Pacific";
}
