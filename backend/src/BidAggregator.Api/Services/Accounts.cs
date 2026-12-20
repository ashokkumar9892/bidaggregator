using System.Security.Cryptography;
using BidAggregator.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BidAggregator.Api.Services;

public class AccountSetup(AppDbContext db, UserManager<AppUser> users, TimeProvider clock)
{
    /// <summary>
    /// Creates the account, or gives an existing one a new password and ends its sessions. Returns the password, which is shown once and never stored.
    /// </summary>
    /// <param name="planRoomId">Null makes a platform administrator. An existing account can never change role or plan room this way.</param>
    public async Task<string> SetPasswordAsync(string email, int? planRoomId, string actor, string? password = null)
    {
        email = email.Trim().ToLowerInvariant();
        if (!CobidImporter.IsEmail(email)) throw new AppException("Enter a valid email address.");
        password ??= "Ba1-" + RandomNumberGenerator.GetString("abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789", 16);
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            Check(await users.CreateAsync(new AppUser { UserName = email, Email = email, PlanRoomId = planRoomId }, password));
        }
        else
        {
            if (user.PlanRoomId != planRoomId) throw new AppException("That email address already belongs to another account.", 409);
            Check(await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), password));
            Check(await users.SetLockoutEndDateAsync(user, null));
        }
        db.Audit(clock.GetUtcNow().UtcDateTime, actor, "account.set_password", detail: new { email, planRoomId });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return password;
    }

    private static void Check(IdentityResult r)
    {
        if (!r.Succeeded) throw new AppException(string.Join(" ", r.Errors.Select(e => e.Description)));
    }
}

/// <summary>Made-up firms and one project for development. Runs only in Development, and only into an empty BidAggregator schema.</summary>
public static class DemoContent
{
    public const string AdminEmail = "admin@bidaggregator.example", PlanRoomEmail = "staff@riverbend.example", Password = "Demo-Password-1";

    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        if (await db.Firms.AnyAsync() || await db.Users.AnyAsync()) return;
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var today = PacificTime.FromUtc(now).Date;

        using (var reader = new StreamReader(Path.Combine(AppContext.BaseDirectory, "SampleData", "cobid-sample.csv")))
            await services.GetRequiredService<CobidImporter>().ImportAsync(CobidImporter.Parse(reader), DateOnly.FromDateTime(today), false, "demo");

        var room = new PlanRoom { Name = "Riverbend Builders Exchange", ContactName = "Sam Rivers", Email = "orders@riverbend.example", BillingAddress = "200 Example Ave, Riverbend, OR 97400" };
        db.PlanRooms.Add(room);
        db.Projects.Add(new Project
        {
            Name = "Riverbend Regional Airport — Taxiway C Rehabilitation", Owner = "Riverbend Airport District", County = "Lane", FundingProgram = "Federal (FAA), DBE goal",
            GoalPercent = 5.4m, PlansUrl = "https://planroom.example/riverbend-taxiway-c", CreatedAt = now,
            ResponseDeadline = PacificTime.ToUtc(today.AddDays(3).AddHours(17)), BidAt = PacificTime.ToUtc(today.AddDays(21).AddHours(14)),
            Trades = await db.Trades.Where(t => new[] { 3, 4, 6, 8, 9 }.Contains(t.Id)).ToListAsync()
        });
        foreach (var type in new[] { ReportType.SubList, ReportType.SupplierList }) (await db.ReportPrices.FindAsync(type))!.Amount = 15m;
        await db.SaveChangesAsync();

        var accounts = services.GetRequiredService<AccountSetup>();
        await accounts.SetPasswordAsync(AdminEmail, null, "demo", Password);
        await accounts.SetPasswordAsync(PlanRoomEmail, room.Id, "demo", Password);
    }
}
