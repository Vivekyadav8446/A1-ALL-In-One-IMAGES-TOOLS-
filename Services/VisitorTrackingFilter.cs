using Microsoft.AspNetCore.Mvc.Filters;

namespace AllInOne.Services;

public class VisitorTrackingFilter : IAsyncActionFilter
{
    private readonly VisitorService _visitorService;
    public VisitorTrackingFilter(VisitorService visitorService) => _visitorService = visitorService;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        var path = httpContext.Request.Path.Value?.ToLower() ?? "";

        // Don't track API calls, downloads, or static files
        if (!path.Contains(".") && !path.Contains("/download") && !path.Contains("/api"))
        {
            var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
            var userAgent = httpContext.Request.Headers["User-Agent"].ToString();
            var isAuth = httpContext.User.Identity?.IsAuthenticated ?? false;
            var email = isAuth ? httpContext.User.Identity?.Name : null;

            // Get or create a Session ID for this browser
            var sessionId = httpContext.Session.GetString("VisitorSessionId");
            if (string.IsNullOrEmpty(sessionId))
            {
                sessionId = Guid.NewGuid().ToString();
                httpContext.Session.SetString("VisitorSessionId", sessionId);
            }

            await _visitorService.RecordVisitAsync(ip, sessionId, userAgent, isAuth, email, path);
        }

        await next();
    }
}