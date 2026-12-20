using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BidAggregator.Api.Data;
using BidAggregator.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BidAggregator.Tests;

/// <summary>
/// Hosts the real API on a disposable SQL Server database, which is dropped and recreated for every run. It refuses any database whose
/// name does not end in "_Tests". Override the server with BIDAGG_TEST_CONNECTION.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@tests.example", Password = "Integration-Test-Pass-42", WebhookPassword = "webhook-test-password";
    public const int Painting = 3, Plumbing = 4, Hvac = 5, Electrical = 6, Paving = 8, Seeding = 9;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public FakeMail Mail { get; } = new();
    public FakeClassifier Classifier { get; } = new();
    public HttpClient Admin { get; private set; } = null!;

    private readonly string connection = Environment.GetEnvironmentVariable("BIDAGG_TEST_CONNECTION")
        ?? "Server=localhost;Database=BidAggregator_Tests;Trusted_Connection=True;TrustServerCertificate=True";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(s => s.AddSingleton<IMailSender>(Mail).AddSingleton<IReplyClassifier>(Classifier));
    }

    public async Task InitializeAsync()
    {
        var server = new SqlConnectionStringBuilder(connection);
        var name = server.InitialCatalog;
        if (!name.EndsWith("_Tests", StringComparison.Ordinal)) throw new InvalidOperationException($"Refusing to run tests against '{name}'. Use a database whose name ends in _Tests.");
        server.InitialCatalog = "master";
        await using (var c = new SqlConnection(server.ConnectionString))
        {
            await c.OpenAsync();
            await using var cmd = c.CreateCommand();
            cmd.CommandText = $"IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END";
            await cmd.ExecuteNonQueryAsync();
        }

        // Program.cs reads settings while the host is being built, so they are given as environment variables.
        foreach (var (k, v) in new Dictionary<string, string>
                 {
                     ["ConnectionStrings__DefaultConnection"] = connection, ["Database__ApplyMigrationsOnStartup"] = "true", ["Seed__DemoContent"] = "false",
                     ["Outreach__WorkerEnabled"] = "false", ["RateLimits__LoginPerMinute"] = "1000", ["RateLimits__PublicPerMinute"] = "10000",
                     ["App__InboundAddress"] = "replies@inbound.example", ["App__WebhookPassword"] = WebhookPassword, ["Email__Host"] = "", ["Anthropic__ApiKey"] = "",
                     ["DataProtection__KeysPath"] = Path.Combine(Path.GetTempPath(), "bidagg-tests-keys")
                 }) Environment.SetEnvironmentVariable(k, v);

        await WithAsync<AppDbContext>(db =>
        {
            var used = db.Database.GetDbConnection().Database;
            return used == name ? Task.CompletedTask : throw new InvalidOperationException($"The API is connected to '{used}', not '{name}'.");
        });
        await ImportAsync(SampleDirectory);
        await WithAsync<AccountSetup>(a => a.SetPasswordAsync(AdminEmail, null, "tests", Password));
        Admin = await SignInAsync(AdminEmail);
    }

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

    public const string Header = "OR Cert ID,Business Name,Contact Name,Email,Phone,County,Certifications,NAICS\n";
    public const string SampleDirectory = Header +
        "E1,Ridgeline Electric,J. Alvarez,ridgeline@firms.example,541-555-0142,Lane,\"DBE, MBE\",238210\n" +
        "E2,Cascade Electric,P. Gomez,cascade@firms.example,541-555-0186,Deschutes,VBE,238210\n" +
        "S1,Green Valley Seeding,T. Moore,green@firms.example,541-555-0123,Lane,DBE,561730\n" +
        "B1,Both Trades Co,B. Finch,both@firms.example,541-555-0131,Lane,WBE,238210; 561730\n" +
        "P1,Basin Paving,R. Castillo,basin@firms.example,541-555-0150,Klamath,DBE,237310\n" +
        "N1,No Email Electric,C. Hale,,541-555-0199,Lane,ESB,238210\n";

    public Task<ImportResult> ImportAsync(string csv, bool allowLargeDrop = false) =>
        WithAsync<CobidImporter, ImportResult>(i => i.ImportAsync(CobidImporter.Parse(new StringReader(csv)), DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)), allowLargeDrop, "tests"));

    public async Task WithAsync<T>(Func<T, Task> use) where T : notnull
    {
        using var scope = Services.CreateScope();
        await use(scope.ServiceProvider.GetRequiredService<T>());
    }

    public async Task<TResult> WithAsync<T, TResult>(Func<T, Task<TResult>> use) where T : notnull
    {
        using var scope = Services.CreateScope();
        return await use(scope.ServiceProvider.GetRequiredService<T>());
    }

    public Task<int> SendDueAsync() => WithAsync<OutreachService, int>(o => o.SendDueAsync());

    /// <summary>A browser with its own cookies that sends the CSRF header.</summary>
    public HttpClient CreateSession(bool csrf = true)
    {
        var cookies = new CookieContainer();
        var client = CreateDefaultClient(new Uri("http://localhost"), csrf ? [new CsrfHandler(cookies), new CookieContainerHandler(cookies)] : [new CookieContainerHandler(cookies)]);
        client.GetAsync("/api/auth/csrf").GetAwaiter().GetResult();
        return client;
    }

    public async Task<HttpClient> SignInAsync(string email, string password = Password)
    {
        var client = CreateSession();
        (await client.PostAsJsonAsync("/api/auth/login", new { email, password })).EnsureSuccessStatusCode();
        await client.GetAsync("/api/auth/csrf"); // the token belongs to the signed-in user
        return client;
    }

    private static int count;

    public async Task<(int Id, HttpClient Client, string Email)> PlanRoomAsync()
    {
        var n = Interlocked.Increment(ref count);
        var email = $"orders{n}@room.example";
        var r = await Admin.PostAsJsonAsync("/api/admin/planrooms", new { name = $"Plan Room {n}", email, billingAddress = "1 Test St", isActive = true });
        var id = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var account = await (await Admin.PostAsJsonAsync($"/api/admin/planrooms/{id}/accounts", new { email = $"staff{n}@room.example" })).Content.ReadFromJsonAsync<JsonElement>();
        return (id, await SignInAsync($"staff{n}@room.example", account.GetProperty("password").GetString()!), email);
    }

    /// <summary>Creates a project, starts outreach and sends the notices.</summary>
    public async Task<TestProject> StartProjectAsync(params int[] tradeIds)
    {
        var name = $"Test Project {Interlocked.Increment(ref count)}";
        var today = PacificTime.FromUtc(DateTime.UtcNow).Date;
        var r = await Admin.PostAsJsonAsync("/api/admin/projects", new { name, owner = "Test Owner", bidAt = today.AddDays(20).AddHours(14), responseDeadline = today.AddDays(10).AddHours(17), tradeIds });
        r.EnsureSuccessStatusCode();
        var id = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        (await Admin.PostAsync($"/api/admin/projects/{id}/start", null)).EnsureSuccessStatusCode();
        await SendDueAsync();
        return new TestProject(this, id, name);
    }
}

public record TestProject(ApiFactory Api, int Id, string Name)
{
    public Task<Invitation> InvitationAsync(string firm) => Api.WithAsync<AppDbContext, Invitation>(db =>
        db.Invitations.AsNoTracking().Include(i => i.Trades).Include(i => i.Firm).SingleAsync(i => i.ProjectId == Id && i.FirmName == firm));

    public async Task<string> LinkAsync(string firm) => Api.Services.GetRequiredService<LinkTokens>().ForAnswer((await InvitationAsync(firm)).Id);

    public async Task<HttpResponseMessage> AnswerAsync(string firm, Dictionary<int, Answer> answers, bool share = true, string? comment = null) =>
        await Api.CreateSession().PostAsJsonAsync($"/api/r/{await LinkAsync(firm)}", new { answers, shareWithSuppliers = share, comment }, ApiFactory.Json);

    /// <summary>Moves the deadline, in hours from now, instead of waiting for it.</summary>
    public Task MoveDeadlineAsync(double hours) => Api.WithAsync<AppDbContext>(db =>
        db.Projects.Where(p => p.Id == Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.ResponseDeadline, DateTime.UtcNow.AddHours(hours))));

    public Task MoveBidAsync(double hours) => Api.WithAsync<AppDbContext>(db =>
        db.Projects.Where(p => p.Id == Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.BidAt, DateTime.UtcNow.AddHours(hours))));

    public async Task<List<Mail>> MailToAsync(string firm)
    {
        var id = (await InvitationAsync(firm)).Id;
        return Api.Mail.Sent.Where(m => m.InvitationId == id).ToList();
    }
}

public sealed class CsrfHandler(CookieContainer cookies) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (cookies.GetCookies(request.RequestUri!)["XSRF-TOKEN"]?.Value is { } token) request.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", token);
        return base.SendAsync(request, ct);
    }
}

public sealed class FakeMail : IMailSender
{
    public ConcurrentQueue<Mail> Sent { get; } = new();
    /// <summary>Addresses that fail, as if the mail server refused them.</summary>
    public ConcurrentDictionary<string, bool> Failing { get; } = new();

    public Task SendAsync(Mail mail, CancellationToken ct)
    {
        if (Failing.ContainsKey(mail.To)) throw new InvalidOperationException("The mail server is down.");
        Sent.Enqueue(mail);
        return Task.CompletedTask;
    }
}

public sealed class FakeClassifier : IReplyClassifier
{
    public Func<string, IReadOnlyList<Trade>, Dictionary<int, ReplyLabel>>? Respond { get; set; }
    public List<string> Seen { get; } = [];
    public bool IsConfigured => Respond is not null;

    public Task<Dictionary<int, ReplyLabel>> ClassifyAsync(string text, IReadOnlyList<Trade> trades, CancellationToken ct)
    {
        Seen.Add(text);
        return Task.FromResult(Respond!(text, trades));
    }
}

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFactory>;
