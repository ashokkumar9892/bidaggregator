using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BidAggregator.Api.Data;
using BidAggregator.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BidAggregator.Tests.ApiFactory;

namespace BidAggregator.Tests;

[Collection("api")]
public class OutreachTests(ApiFactory api) : IDisposable
{
    public void Dispose()
    {
        api.Classifier.Respond = null;
        api.Mail.Failing.Clear();
    }

    // ---- Notices and reminders ----

    [Fact]
    public async Task Each_matching_firm_gets_one_email_covering_all_its_trades()
    {
        var project = await api.StartProjectAsync(Electrical, Seeding);
        await api.SendDueAsync();
        var mail = Assert.Single(await project.MailToAsync("Both Trades Co"));
        Assert.Contains("Electrical", mail.Text);
        Assert.Contains("Hydroseeding", mail.Text);
        Assert.Contains($"/r/{await project.LinkAsync("Both Trades Co")}/yes", mail.Text);
        Assert.DoesNotContain("both@firms.example", mail.Text);
        Assert.NotNull(mail.UnsubscribeUrl);
        Assert.Equal(HttpStatusCode.Conflict, (await api.Admin.PostAsync($"/api/admin/projects/{project.Id}/start", null)).StatusCode);

        var detail = await api.Admin.GetFromJsonAsync<JsonElement>($"/api/admin/projects/{project.Id}");
        var firms = detail.GetProperty("firms").EnumerateArray().Select(f => f.GetProperty("firmName").GetString()!).ToArray();
        Assert.Equal(["Both Trades Co", "Cascade Electric", "Green Valley Seeding", "Ridgeline Electric"], firms); // not paving, not the firm without an address
    }

    [Fact]
    public async Task Opening_a_link_never_records_an_answer()
    {
        var project = await api.StartProjectAsync(Electrical);
        await api.CreateSession().GetAsync($"/api/r/{await project.LinkAsync("Ridgeline Electric")}");
        Assert.Null((await project.InvitationAsync("Ridgeline Electric")).Trades.Single().Answer);
        Assert.Equal(HttpStatusCode.NoContent, (await project.AnswerAsync("Ridgeline Electric", new() { [Electrical] = Answer.Bidding })).StatusCode);
        Assert.Equal(Answer.Bidding, (await project.InvitationAsync("Ridgeline Electric")).Trades.Single().Answer);
    }

    [Fact]
    public async Task One_reminder_goes_to_firms_that_have_not_answered_in_the_last_day()
    {
        var project = await api.StartProjectAsync(Electrical);
        await project.AnswerAsync("Ridgeline Electric", new() { [Electrical] = Answer.NotBidding });
        await project.MoveDeadlineAsync(20);
        await api.SendDueAsync();
        Assert.Single(await project.MailToAsync("Cascade Electric")); // the notice went out minutes ago

        await api.WithAsync<AppDbContext>(db => db.Invitations.Where(i => i.ProjectId == project.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.SentAt, DateTime.UtcNow.AddHours(-30))));
        await project.MoveDeadlineAsync(30);
        await api.SendDueAsync();
        Assert.Single(await project.MailToAsync("Cascade Electric")); // too early

        await project.MoveDeadlineAsync(20);
        await Task.WhenAll(api.SendDueAsync(), api.SendDueAsync());
        await api.SendDueAsync();
        var mails = await project.MailToAsync("Cascade Electric");
        Assert.Equal(2, mails.Count);
        Assert.StartsWith("Reminder", mails[1].Subject);
        Assert.Single(await project.MailToAsync("Ridgeline Electric"));
    }

    [Fact]
    public async Task A_failed_notice_is_retried_and_is_not_reported_as_sent_until_it_is()
    {
        api.Mail.Failing["ridgeline@firms.example"] = true;
        var project = await api.StartProjectAsync(Electrical);
        var i = await project.InvitationAsync("Ridgeline Electric");
        Assert.Null(i.SentAt);
        Assert.NotNull(i.SendError);
        Assert.DoesNotContain("Ridgeline", await api.Admin.GetStringAsync($"/api/admin/projects/{project.Id}/preview/OutreachRecord.csv"));

        api.Mail.Failing.Clear();
        await api.WithAsync<AppDbContext>(db => db.Invitations.Where(x => x.Id == i.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.SendClaimedAt, DateTime.UtcNow.AddMinutes(-11))));
        await api.SendDueAsync();
        Assert.Single(await project.MailToAsync("Ridgeline Electric"));
        Assert.Contains("Ridgeline", await api.Admin.GetStringAsync($"/api/admin/projects/{project.Id}/preview/OutreachRecord.csv"));
    }

    [Fact]
    public async Task Opting_out_and_preferences_are_respected()
    {
        var first = await api.StartProjectAsync(Electrical, Seeding);
        var tokens = api.Services.GetRequiredService<LinkTokens>();
        var both = $"/api/u/{tokens.ForPreferences((await first.InvitationAsync("Both Trades Co")).FirmId)}";
        var green = $"/api/u/{tokens.ForPreferences((await first.InvitationAsync("Green Valley Seeding")).FirmId)}";
        var client = api.CreateSession(csrf: false); // mail apps have no session
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(green)).StatusCode);
            Assert.Null((await first.InvitationAsync("Green Valley Seeding")).Firm!.OptedOutAt); // opening the page changes nothing
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(green + "/one-click", new FormUrlEncodedContent([new("List-Unsubscribe", "One-Click")]))).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(both, new { optOut = false, tradeIds = new[] { Seeding } })).StatusCode);

            var second = await api.StartProjectAsync(Electrical, Seeding);
            await api.WithAsync<AppDbContext>(async db =>
            {
                Assert.False(await db.Invitations.AnyAsync(i => i.ProjectId == second.Id && i.FirmName == "Green Valley Seeding"));
                Assert.Equal(Seeding, (await db.InvitationTrades.SingleAsync(t => t.Invitation!.ProjectId == second.Id && t.Invitation.FirmName == "Both Trades Co")).TradeId);
            });

            // A new import does not bring an opted-out firm back.
            await api.ImportAsync(SampleDirectory);
            Assert.NotNull((await first.InvitationAsync("Green Valley Seeding")).Firm!.OptedOutAt);
        }
        finally
        {
            foreach (var url in new[] { both, green }) (await client.PostAsJsonAsync(url, new { optOut = false })).EnsureSuccessStatusCode();
        }
    }

    // ---- Free-text replies ----

    private async Task<Reply> ReplyAsync(TestProject p, string firm, string text, string? externalId = null)
    {
        var id = (await p.InvitationAsync(firm)).Id;
        await api.WithAsync<ReplyService>(s => s.ReceiveAsync(id, ReplySource.Email, text, externalId));
        return await api.WithAsync<AppDbContext, Reply>(db => db.Replies.AsNoTracking().OrderBy(r => r.Id).LastAsync(r => r.InvitationId == id));
    }

    [Theory]
    [InlineData("Yes, about $42,500.00 for it", "Yes, about [amount removed] for it")]
    [InlineData("US$ 1.2 million, or 3,000 dollars less", "[amount removed], or [amount removed] less")]
    [InlineData("Around $40k. Call 541-555-0142 about sheet 12", "Around [amount removed]. Call 541-555-0142 about sheet 12")]
    public void Amounts_are_removed(string text, string expected) => Assert.Equal(expected, ReplyService.RemoveAmounts(text));

    [Fact]
    public async Task The_AI_fills_in_clear_answers_and_never_sees_prices()
    {
        api.Classifier.Respond = (_, trades) => trades.ToDictionary(t => t.Id, t => t.Id == Electrical ? ReplyLabel.Bidding : ReplyLabel.NotBidding);
        var project = await api.StartProjectAsync(Electrical, Seeding);
        var reply = await ReplyAsync(project, "Both Trades Co", "Electrical yes for $9,000, seeding no");
        Assert.False(reply.NeedsReview);
        Assert.DoesNotContain("9,000", reply.Body + api.Classifier.Seen[^1]);
        var answers = (await project.InvitationAsync("Both Trades Co")).Trades.ToDictionary(t => t.TradeId, t => t.Answer);
        Assert.Equal(Answer.Bidding, answers[Electrical]);
        Assert.Equal(Answer.NotBidding, answers[Seeding]);
    }

    [Fact]
    public async Task Unclear_conflicting_and_failed_replies_wait_for_a_person()
    {
        var project = await api.StartProjectAsync(Electrical);
        Assert.True((await ReplyAsync(project, "Cascade Electric", "Out of office")).NeedsReview); // no AI key
        api.Classifier.Respond = (_, _) => throw new InvalidOperationException("AI is down");
        Assert.True((await ReplyAsync(project, "Cascade Electric", "Yes")).NeedsReview);
        api.Classifier.Respond = (_, t) => t.ToDictionary(x => x.Id, _ => ReplyLabel.Unclear);
        Assert.True((await ReplyAsync(project, "Cascade Electric", "Maybe")).NeedsReview);
        Assert.Null((await project.InvitationAsync("Cascade Electric")).Trades.Single().Answer);

        // The AI may not overturn what the firm tapped.
        await project.AnswerAsync("Ridgeline Electric", new() { [Electrical] = Answer.Bidding });
        api.Classifier.Respond = (_, t) => t.ToDictionary(x => x.Id, _ => ReplyLabel.NotBidding);
        var conflict = await ReplyAsync(project, "Ridgeline Electric", "Actually we are out");
        Assert.True(conflict.NeedsReview);
        Assert.Equal(Answer.Bidding, (await project.InvitationAsync("Ridgeline Electric")).Trades.Single().Answer);

        Assert.Contains("Actually we are out", await api.Admin.GetStringAsync("/api/admin/replies"));
        var review = new { answers = new Dictionary<int, string> { [Electrical] = "NotBidding" } };
        Assert.Equal(HttpStatusCode.NoContent, (await api.Admin.PostAsJsonAsync($"/api/admin/replies/{conflict.Id}", review)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await api.Admin.PostAsJsonAsync($"/api/admin/replies/{conflict.Id}", review)).StatusCode);
        var trade = (await project.InvitationAsync("Ridgeline Electric")).Trades.Single();
        Assert.Equal((Answer.NotBidding, conflict.ReceivedAt), (trade.Answer, trade.AnsweredAt));
    }

    [Fact]
    public void Only_complete_valid_labels_are_accepted_from_the_AI()
    {
        Trade[] trades = [new() { Id = 6, Division = "26", Name = "Electrical" }];
        Assert.Equal(ReplyLabel.Bidding, ClaudeReplyClassifier.ParseLabels("""{"trade_6":"Bidding"}""", trades)[6]);
        foreach (var bad in new[] { "{}", """{"trade_6":"0"}""", """{"trade_6":"Yes"}""", "not json" })
            Assert.ThrowsAny<Exception>(() => ClaudeReplyClassifier.ParseLabels(bad, trades));
    }

    // ---- Mail provider webhook ----

    private Task<HttpResponseMessage> WebhookAsync(object body, string? password = WebhookPassword)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/postmark") { Content = JsonContent.Create(body) };
        if (password is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"postmark:{password}")));
        return api.CreateSession(csrf: false).SendAsync(request);
    }

    private static Dictionary<string, object> Event(string recordType, int invitationId, string? type = null) =>
        new() { ["RecordType"] = recordType, ["Type"] = type ?? "", ["Metadata"] = new Dictionary<string, string> { ["invitation-id"] = invitationId.ToString() } };

    [Fact]
    public async Task The_webhook_records_delivery_bounces_and_email_replies_once()
    {
        var project = await api.StartProjectAsync(Electrical);
        var id = (await project.InvitationAsync("Cascade Electric")).Id;
        Assert.Equal(HttpStatusCode.Unauthorized, (await WebhookAsync(Event("Delivery", id), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await WebhookAsync(Event("Delivery", id), "wrong")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await WebhookAsync(Event("Delivery", id))).StatusCode);
        await WebhookAsync(Event("Bounce", id, "SoftBounce"));
        var i = await project.InvitationAsync("Cascade Electric");
        Assert.NotNull(i.DeliveredAt);
        Assert.Null(i.BouncedAt);
        await WebhookAsync(Event("Bounce", id, "HardBounce"));
        Assert.Contains("Email returned undeliverable", await api.Admin.GetStringAsync($"/api/admin/projects/{project.Id}/preview/OutreachRecord.csv"));

        var hash = api.Services.GetRequiredService<LinkTokens>().ReplyAddress(id)!.Split('+', '@')[1].ToUpperInvariant(); // some mail systems change the case
        for (var n = 0; n < 2; n++) await WebhookAsync(new Dictionary<string, string> { ["MailboxHash"] = hash, ["MessageID"] = $"msg-{id}", ["StrippedTextReply"] = "Count us in for $5,000", ["TextBody"] = "ignored" });
        await api.WithAsync<AppDbContext>(async db => Assert.Equal("Count us in for [amount removed]", (await db.Replies.SingleAsync(r => r.InvitationId == id)).Body));
    }

    // ---- Directory import ----

    [Fact]
    public void Import_merges_rows_and_reports_problems()
    {
        var d = CobidImporter.Parse(new StringReader("Certification Number,Company Name,E-mail,Certification Type,NAICS Codes\n1,A,a@a.example,DBE,238210 - Electrical; 999\n1,A,,VBE,\n2,B,not-an-email,XYZ,238220\n,C,,,\n"));
        Assert.Equal(2, d.Firms.Count);
        Assert.Equal([CertificationType.DBE, CertificationType.SDVBE], d.Firms[0].Certifications.Order());
        Assert.Contains((CodeSystem.Naics, "238210"), d.Firms[0].Codes);
        Assert.Null(d.Firms[1].Email);
        Assert.Equal(3, d.Warnings.Count);
        Assert.Throws<AppException>(() => CobidImporter.Parse(new StringReader("Name,Email\nA,b\n")));
    }

    [Fact]
    public async Task Import_keeps_corrections_and_refuses_a_file_that_looks_incomplete()
    {
        var search = await api.Admin.GetFromJsonAsync<JsonElement>("/api/admin/firms?q=Basin");
        var id = search.GetProperty("firms")[0].GetProperty("id").GetInt32();
        (await api.Admin.PutAsJsonAsync($"/api/admin/firms/{id}", new { emailOverride = "Estimating@Basin.example" })).EnsureSuccessStatusCode();
        try
        {
            await api.ImportAsync(SampleDirectory.Replace("basin@firms.example", "new@firms.example").Replace("237310", "237310; 238910"));
            await api.ImportAsync(SampleDirectory); // drops the extra code again
            await api.WithAsync<AppDbContext>(async db =>
            {
                var firm = await db.Firms.Include(f => f.Codes).SingleAsync(f => f.Id == id);
                Assert.Equal("estimating@basin.example", firm.BestEmail);
                Assert.Equal("237310", Assert.Single(firm.Codes).Code);
            });

            var partial = Header + "E1,Ridgeline Electric,,ridgeline@firms.example,,Lane,DBE,238210\n";
            await Assert.ThrowsAsync<AppException>(() => api.ImportAsync(partial));
            Assert.Equal(5, (await api.ImportAsync(partial, allowLargeDrop: true)).LostCertification);
            await api.WithAsync<AppDbContext>(async db => Assert.Equal(6, await db.Firms.CountAsync())); // history stays
        }
        finally
        {
            await api.ImportAsync(SampleDirectory);
            (await api.Admin.PutAsJsonAsync($"/api/admin/firms/{id}", new { })).EnsureSuccessStatusCode();
        }
    }

    // ---- Orders and invoices ----

    [Fact]
    public async Task An_order_is_delivered_once_after_the_deadline_with_one_invoice()
    {
        var project = await api.StartProjectAsync(Electrical);
        var (_, room, email) = await api.PlanRoomAsync();
        var order = new { projectId = project.Id, reportType = "OutreachRecord", reference = "Bid 7" };
        var clicks = await Task.WhenAll(room.PostAsJsonAsync("/api/planroom/orders", order), room.PostAsJsonAsync("/api/planroom/orders", order));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], clicks.Select(c => c.StatusCode).Order());
        var id = (await room.GetFromJsonAsync<JsonElement>("/api/planroom/orders"))[0].GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.Conflict, (await api.Admin.PostAsync($"/api/admin/orders/{id}/deliver", null)).StatusCode); // answers still coming in
        Assert.Equal(HttpStatusCode.NotFound, (await room.GetAsync($"/api/planroom/orders/{id}/Report")).StatusCode);

        await project.MoveDeadlineAsync(-1);
        api.Mail.Failing[email] = true;
        Assert.Contains("false", await (await api.Admin.PostAsync($"/api/admin/orders/{id}/deliver", null)).Content.ReadAsStringAsync());
        var report = await room.GetByteArrayAsync($"/api/planroom/orders/{id}/Report");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(report[..4]));
        var invoice = (await room.GetFromJsonAsync<JsonElement>("/api/planroom/orders"))[0].GetProperty("invoiceNumber").GetInt32();

        api.Mail.Failing.Clear();
        for (var n = 0; n < 2; n++) Assert.Contains("true", await (await api.Admin.PostAsync($"/api/admin/orders/{id}/deliver", null)).Content.ReadAsStringAsync());
        var mail = Assert.Single(api.Mail.Sent, m => m.To == email);
        Assert.Equal(3, mail.Attachments.Count);
        Assert.Equal(report, mail.Attachments[0].Content); // resent as first frozen
        Assert.Contains($"BA-{invoice}", mail.Subject);

        // A late answer does not change what was delivered, but shows as late from then on.
        await project.AnswerAsync("Ridgeline Electric", new() { [Electrical] = Answer.Bidding });
        Assert.Equal(report, await room.GetByteArrayAsync($"/api/planroom/orders/{id}/Report"));
        Assert.Contains("Answered after the deadline", await api.Admin.GetStringAsync($"/api/admin/projects/{project.Id}/preview/OutreachRecord.csv"));

        var month = PacificTime.FromUtc(DateTime.UtcNow).ToString("yyyy-MM");
        Assert.Contains($"BA-{invoice}", await api.Admin.GetStringAsync($"/api/admin/orders.csv?month={month}"));
        Assert.DoesNotContain($"BA-{invoice}", await api.Admin.GetStringAsync("/api/admin/orders.csv?month=2020-01"));
    }

    [Fact]
    public async Task A_report_without_a_price_cannot_be_ordered_and_an_open_order_can_be_cancelled()
    {
        var project = await api.StartProjectAsync(Electrical);
        var (_, room, _) = await api.PlanRoomAsync();
        (await api.Admin.PutAsJsonAsync("/api/admin/prices/SubList", new { amount = (decimal?)null })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await room.PostAsJsonAsync("/api/planroom/orders", new { projectId = project.Id, reportType = "SubList" })).StatusCode);

        var id = (await (await room.PostAsJsonAsync("/api/planroom/orders", new { projectId = project.Id, reportType = "OutreachRecord" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await api.Admin.PostAsync($"/api/admin/orders/{id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await api.Admin.PostAsync($"/api/admin/orders/{id}/cancel", null)).StatusCode);
        await project.MoveDeadlineAsync(-1);
        Assert.Equal(HttpStatusCode.Conflict, (await api.Admin.PostAsync($"/api/admin/orders/{id}/deliver", null)).StatusCode);
    }

    [Fact]
    public void Spreadsheet_cells_cannot_run_as_formulas() =>
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\")\",\"plain\"", Encoding.UTF8.GetString(ReportService.Csv([["=HYPERLINK(\"x\")", "plain"]])));
}
