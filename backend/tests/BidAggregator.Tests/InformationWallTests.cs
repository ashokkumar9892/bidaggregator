using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BidAggregator.Api.Data;
using BidAggregator.Api.Services;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BidAggregator.Tests.ApiFactory;

namespace BidAggregator.Tests;

/// <summary>Who may see what. These are the promises made to firms, contractors, supply houses and plan rooms.</summary>
[Collection("api")]
public class InformationWallTests(ApiFactory api)
{
    private static string[] Properties(JsonElement e) => e.EnumerateObject().Select(p => p.Name).Order().ToArray();

    private static async Task<int> OrderAsync(HttpClient client, TestProject p, ReportType type, int? tradeId = null, string reference = "")
    {
        var r = await client.PostAsJsonAsync("/api/planroom/orders", new { projectId = p.Id, reportType = type, tradeId, reference }, Json);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task SetPriceAsync(ReportType type) => (await api.Admin.PutAsJsonAsync($"/api/admin/prices/{type}", new { amount = 15m })).EnsureSuccessStatusCode();

    [Fact]
    public async Task Every_endpoint_is_closed_to_the_wrong_kind_of_user()
    {
        var (_, room, _) = await api.PlanRoomAsync();
        var anonymous = api.CreateSession();
        string[] open = ["Auth", "Firm", "MailWebhook"];
        var tested = 0;
        foreach (var e in api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>())
        {
            if (e.Metadata.GetMetadata<ControllerActionDescriptor>() is not { } action || open.Contains(action.ControllerName)) continue;
            var path = "/" + System.Text.RegularExpressions.Regex.Replace(e.RoutePattern.RawText!, @"\{[^{}]*(\{[^{}]*\}[^{}]*)*\}", m =>
                m.Value.StartsWith("{type") ? "OutreachRecord" : m.Value.StartsWith("{format") ? "pdf" : m.Value.StartsWith("{file") ? "Report" : "999999");
            foreach (var method in e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods)
            {
                HttpRequestMessage Request() => new(new HttpMethod(method), path) { Content = method == "GET" ? null : new StringContent("{}", Encoding.UTF8, "application/json") };
                Assert.True((await anonymous.SendAsync(Request())).StatusCode == HttpStatusCode.Unauthorized, $"anonymous {method} {path}");
                var wrong = path.StartsWith("/api/planroom/") ? api.Admin : room;
                Assert.True((await wrong.SendAsync(Request())).StatusCode == HttpStatusCode.Forbidden, $"wrong role {method} {path}");
                tested++;
            }
        }
        Assert.True(tested >= 25, $"only {tested} endpoints were checked");
    }

    [Fact]
    public async Task A_plan_room_cannot_reach_another_plan_rooms_orders()
    {
        var project = await api.StartProjectAsync(Electrical);
        var (_, mine, _) = await api.PlanRoomAsync();
        var (_, other, _) = await api.PlanRoomAsync();
        var id = await OrderAsync(mine, project, ReportType.OutreachRecord, reference: "SECRET-BIDDER");
        await project.MoveDeadlineAsync(-1);
        (await api.Admin.PostAsync($"/api/admin/orders/{id}/deliver", null)).EnsureSuccessStatusCode();

        foreach (var file in Enum.GetNames<OrderFile>())
        {
            Assert.Equal(HttpStatusCode.OK, (await mine.GetAsync($"/api/planroom/orders/{id}/{file}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/planroom/orders/{id}/{file}")).StatusCode);
        }
        Assert.Contains("SECRET-BIDDER", await mine.GetStringAsync("/api/planroom/orders"));
        Assert.Equal("[]", await other.GetStringAsync("/api/planroom/orders"));
        // Having seen no order, another plan room can still place the same one: no conflict reveals the first.
        await project.MoveDeadlineAsync(5);
        await OrderAsync(other, project, ReportType.OutreachRecord, reference: "SECRET-BIDDER");
    }

    [Fact]
    public async Task Before_ordering_a_plan_room_sees_only_that_the_job_exists()
    {
        var project = await api.StartProjectAsync(Electrical);
        await project.AnswerAsync("Ridgeline Electric", new() { [Electrical] = Answer.Bidding });
        var (_, room, _) = await api.PlanRoomAsync();
        var offers = await room.GetFromJsonAsync<JsonElement>("/api/planroom/offers");
        var offer = offers.GetProperty("projects").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == project.Id);
        Assert.Equal(["bidAt", "id", "name", "owner", "responseDeadline", "trades"], Properties(offer));
        Assert.Equal(["id", "label"], Properties(offer.GetProperty("trades")[0]));
    }

    [Fact]
    public async Task A_disabled_plan_room_loses_access_at_once()
    {
        var (id, room, email) = await api.PlanRoomAsync();
        Assert.Equal(HttpStatusCode.OK, (await room.GetAsync("/api/planroom/orders")).StatusCode);
        (await api.Admin.PutAsJsonAsync($"/api/admin/planrooms/{id}", new { name = $"Closed {id}", email, billingAddress = "1 Test St", isActive = false })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await room.GetAsync("/api/planroom/orders")).StatusCode);
    }

    [Fact]
    public async Task A_supplier_list_is_one_trade_only_and_respects_each_firms_choice()
    {
        await SetPriceAsync(ReportType.SupplierList);
        var project = await api.StartProjectAsync(Electrical, Seeding);
        await project.AnswerAsync("Ridgeline Electric", new() { [Electrical] = Answer.Bidding });
        await project.AnswerAsync("Both Trades Co", new() { [Electrical] = Answer.Bidding, [Seeding] = Answer.Bidding }, share: false);
        await project.AnswerAsync("Green Valley Seeding", new() { [Seeding] = Answer.Bidding });
        await project.AnswerAsync("Cascade Electric", new() { [Electrical] = Answer.NotBidding });

        var (_, room, _) = await api.PlanRoomAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await room.PostAsJsonAsync("/api/planroom/orders", new { projectId = project.Id, reportType = "SupplierList" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await room.PostAsJsonAsync("/api/planroom/orders", new { projectId = project.Id, reportType = "SupplierList", tradeId = Paving })).StatusCode);
        var id = await OrderAsync(room, project, ReportType.SupplierList, Electrical);
        await project.MoveDeadlineAsync(-1);
        (await api.Admin.PostAsync($"/api/admin/orders/{id}/deliver", null)).EnsureSuccessStatusCode();

        var csv = await room.GetStringAsync($"/api/planroom/orders/{id}/Data");
        Assert.Contains("Ridgeline Electric", csv);
        Assert.DoesNotContain("Both Trades Co", csv);       // asked not to be shared with suppliers
        Assert.DoesNotContain("Green Valley", csv);         // another trade
        Assert.DoesNotContain("Cascade", csv);              // declined

        // Contractors still see the firm that only opted out of supplier sharing.
        var subs = await api.Admin.GetStringAsync($"/api/admin/projects/{project.Id}/preview/SubList.csv");
        Assert.Contains("Both Trades Co", subs);
        Assert.DoesNotContain("Cascade", subs);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.Admin.GetAsync($"/api/admin/projects/{project.Id}/preview/SupplierList.csv")).StatusCode);
    }

    [Fact]
    public async Task An_answer_link_shows_only_the_firms_own_notice()
    {
        var project = await api.StartProjectAsync(Electrical, Seeding);
        await project.AnswerAsync("Ridgeline Electric", new() { [Electrical] = Answer.Bidding });
        var page = await api.CreateSession().GetFromJsonAsync<JsonElement>($"/api/r/{await project.LinkAsync("Cascade Electric")}");
        Assert.Equal(["bidAt", "firmName", "owner", "plansUrl", "projectName", "responseDeadline", "shareWithSuppliers", "trades"], Properties(page));
        Assert.Equal("Cascade Electric", page.GetProperty("firmName").GetString());
        Assert.Equal(Electrical, Assert.Single(page.GetProperty("trades").EnumerateArray()).GetProperty("id").GetInt32());

        // A trade that was not on the notice cannot be answered.
        Assert.Equal(HttpStatusCode.BadRequest, (await project.AnswerAsync("Cascade Electric", new() { [Seeding] = Answer.Bidding })).StatusCode);
    }

    [Fact]
    public async Task Links_cannot_be_forged_reused_for_another_purpose_or_used_after_the_bid()
    {
        var project = await api.StartProjectAsync(Electrical);
        var tokens = api.Services.GetRequiredService<LinkTokens>();
        var mine = await project.InvitationAsync("Ridgeline Electric");
        var other = await project.InvitationAsync("Cascade Electric");
        var token = tokens.ForAnswer(mine.Id);
        var client = api.CreateSession();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/r/{token}")).StatusCode);
        foreach (var bad in new[] { token.Replace($"{mine.Id}-", $"{other.Id}-"), token[..^1], $"{mine.Id}-", "x", tokens.ForPreferences(mine.Id), tokens.ReplyAddress(mine.Id)!.Split('+', '@')[1] })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/r/{bad}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/r/{bad}", new { answers = new Dictionary<int, string> { [Electrical] = "Bidding" }, shareWithSuppliers = true })).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/u/{token}")).StatusCode);

        await project.MoveDeadlineAsync(-2);
        await project.MoveBidAsync(-1);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/r/{token}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await project.AnswerAsync("Ridgeline Electric", new() { [Electrical] = Answer.Bidding })).StatusCode);
    }

    [Fact]
    public async Task Changes_made_with_a_sign_in_cookie_need_the_csrf_header()
    {
        var client = api.CreateSession(csrf: false);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/login", new { email = AdminEmail, password = Password })).StatusCode);
    }

    [Fact]
    public async Task Outreach_history_cannot_be_rewritten()
    {
        await api.StartProjectAsync(Electrical);
        await api.WithAsync<AppDbContext>(async db =>
        {
            var before = await db.AuditEvents.CountAsync();
            Assert.True(before > 0);
            await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync("UPDATE bidagg.AuditEvents SET Actor = 'x'"));
            await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync("DELETE FROM bidagg.AuditEvents"));
            Assert.Equal(before, await db.AuditEvents.CountAsync());
        });
    }

    [Fact]
    public Task Nothing_is_created_outside_our_own_schema() => api.WithAsync<AppDbContext>(async db =>
    {
        var schemas = await db.Database.SqlQueryRaw<string>("SELECT DISTINCT SCHEMA_NAME(schema_id) AS [Value] FROM sys.objects WHERE is_ms_shipped = 0").ToListAsync();
        Assert.Equal(AppDbContext.Schema, Assert.Single(schemas));
    });
}
