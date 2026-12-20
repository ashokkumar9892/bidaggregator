using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using BidAggregator.Api;
using BidAggregator.Api.Data;
using BidAggregator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

// Free for companies under USD 1M revenue: https://www.questpdf.com/license
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var env = builder.Environment;

var connection = config.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection, sql => sql.CommandTimeout(60).MigrationsHistoryTable("__EFMigrationsHistory", AppDbContext.Schema)));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<AppSettings>();
builder.Services.AddSingleton<LinkTokens>();
builder.Services.AddSingleton<NoticeComposer>();
builder.Services.AddSingleton<IReplyClassifier, ClaudeReplyClassifier>();
if (!string.IsNullOrWhiteSpace(config["Email:Host"])) builder.Services.AddSingleton<IMailSender, SmtpMailSender>();
else if (env.IsDevelopment()) builder.Services.AddSingleton<IMailSender>(new FolderMailSender(Path.Combine(env.ContentRootPath, "App_Data", "outbox")));
else throw new InvalidOperationException("Email:Host is not configured.");
builder.Services.AddScoped<CobidImporter>();
builder.Services.AddScoped<OutreachService>();
builder.Services.AddScoped<AnswerService>();
builder.Services.AddScoped<ReplyService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<AccountSetup>();
builder.Services.AddHostedService<OutreachWorker>();

// ---- Sign-in. Accounts are BidAggregator's own: they are separate from the newspaper's accounts in the same database. ----
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUser>();
var keysPath = config["DataProtection:KeysPath"];
if (string.IsNullOrWhiteSpace(keysPath)) keysPath = Path.Combine(env.ContentRootPath, "App_Data", "keys");
builder.Services.AddDataProtection().SetApplicationName("BidAggregator").PersistKeysToFileSystem(Directory.CreateDirectory(keysPath));
builder.Services.AddIdentityCore<AppUser>(o =>
    {
        o.Password.RequiredLength = 12;
        o.Password.RequireNonAlphanumeric = false;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        o.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<AppDbContext>().AddSignInManager().AddDefaultTokenProviders();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));
var secure = env.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = ".BidAgg.Auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = secure;
    o.ExpireTimeSpan = TimeSpan.FromHours(12);
    o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "X-XSRF-TOKEN";
    o.Cookie.Name = ".BidAgg.Antiforgery";
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = secure;
});
builder.Services.AddScoped<IAuthorizationHandler, RoleHandler>();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Admin, p => p.RequireAuthenticatedUser().AddRequirements(new RoleRequirement(admin: true)))
    .AddPolicy(Policies.PlanRoom, p => p.RequireAuthenticatedUser().AddRequirements(new RoleRequirement(admin: false)))
    // Anything without its own rule needs an administrator. Public endpoints say so with [AllowAnonymous].
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(new RoleRequirement(admin: true)).Build());

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    static string Client(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(Client(ctx),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = config.GetValue("RateLimits:LoginPerMinute", 10), Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("public", ctx => RateLimitPartition.GetFixedWindowLimiter(Client(ctx),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = config.GetValue("RateLimits:PublicPerMinute", 120), Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = config.GetValue("ForwardedHeaders:ForwardLimit", 2);
    // For Azure App Service and similar, where proxy addresses change. The API must then be reachable only through them.
    if (config.GetValue("ForwardedHeaders:TrustAllProxies", false))
    {
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
    }
});

builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();
_ = app.Services.GetRequiredService<AppSettings>(); // fail at start, not on the first notice

// ---- Command line: create an administrator (or give one a new password), then exit ----
if (args is ["create-admin", var adminEmail])
{
    using var scope = app.Services.CreateScope();
    Console.WriteLine($"Password for {adminEmail}: {await scope.ServiceProvider.GetRequiredService<AccountSetup>().SetPasswordAsync(adminEmail, null, "command-line")}");
    return;
}

using (var scope = app.Services.CreateScope())
{
    if (config.GetValue("Database:ApplyMigrationsOnStartup", false)) await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    if (env.IsDevelopment() && config.GetValue("Seed:DemoContent", false)) await DemoContent.SeedAsync(scope.ServiceProvider);
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
if (!env.IsDevelopment()) app.UseHsts();
app.Use((ctx, next) =>
{
    var h = ctx.Response.Headers;
    h.XContentTypeOptions = "nosniff";
    h.XFrameOptions = "DENY";
    h["Referrer-Policy"] = "no-referrer";
    h.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
    h.CacheControl = "no-store";
    return next();
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program;
