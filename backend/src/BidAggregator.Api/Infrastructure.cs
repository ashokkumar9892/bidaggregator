using System.Security.Claims;
using BidAggregator.Api.Data;
using BidAggregator.Api.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace BidAggregator.Api;

public static class Policies
{
    public const string Admin = "Admin";
    public const string PlanRoom = "PlanRoom";
}

/// <summary>The signed-in account, read from the database once per request, so a change of plan room applies at once.</summary>
public class CurrentUser(AppDbContext db, IHttpContextAccessor http)
{
    private AppUser? user;
    private bool loaded;

    public async Task<AppUser?> GetAsync()
    {
        if (loaded) return user;
        loaded = true;
        if (http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } id)
            user = await db.Users.AsNoTracking().Include(u => u.PlanRoom).FirstOrDefaultAsync(u => u.Id == id);
        return user;
    }

    public async Task<string> EmailAsync() => (await GetAsync())?.Email ?? throw new UnauthorizedAccessException();
    public async Task<int> PlanRoomIdAsync() => (await GetAsync())?.PlanRoomId ?? throw new UnauthorizedAccessException();
}

public class RoleRequirement(bool admin) : IAuthorizationRequirement
{
    public bool Admin { get; } = admin;
}

/// <summary>An administrator has no plan room. Plan room staff have an active one. Nobody is both.</summary>
public class RoleHandler(CurrentUser current) : AuthorizationHandler<RoleRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, RoleRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true || await current.GetAsync() is not { } u) return;
        if (requirement.Admin ? u.PlanRoomId is null : u.PlanRoom is { IsActive: true }) context.Succeed(requirement);
    }
}

/// <summary>CSRF protection for cookie sign-ins: the website echoes the XSRF-TOKEN cookie in the X-XSRF-TOKEN header.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ValidateCsrfAttribute : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method)) return;
        try
        {
            await context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            context.Result = new ObjectResult(new ProblemDetails { Status = 400, Type = "csrf", Title = "Your session token has expired. Please try again." }) { StatusCode = 400 };
        }
    }
}

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            AppException a => (a.StatusCode, a.Message),
            BadHttpRequestException b => (b.StatusCode, "The request could not be processed."),
            UnauthorizedAccessException => (401, "Please sign in."),
            _ => (500, "Something went wrong. Please try again.")
        };
        // The path is left out because answer links carry their token in it.
        if (status == 500) logger.LogError(exception, "Unhandled exception for {Method} {Endpoint}", ctx.Request.Method, ctx.GetEndpoint()?.DisplayName);
        ctx.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = ctx, ProblemDetails = new ProblemDetails { Status = status, Title = title } });
    }
}
