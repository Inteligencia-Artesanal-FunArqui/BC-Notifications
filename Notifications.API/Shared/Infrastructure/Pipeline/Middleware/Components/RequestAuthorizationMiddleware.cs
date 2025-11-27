using OsitoPolar.Notifications.Service.Shared.Domain.Model;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Tokens.JWT.Services;

namespace OsitoPolar.Notifications.Service.Shared.Infrastructure.Pipeline.Middleware.Components;

/// <summary>
/// Middleware to validate JWT tokens and set user context
/// This middleware validates tokens using the same secret as IAM Service
/// </summary>
public class RequestAuthorizationMiddleware
{
    private readonly RequestDelegate _next;

    public RequestAuthorizationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ITokenService tokenService)
    {
        Console.WriteLine($"[Notifications-Middleware] Processing: {context.Request.Method} {context.Request.Path}");

        // Skip authorization for swagger endpoints
        var path = context.Request.Path.Value?.ToLower() ?? "";
        if (path.Contains("/swagger"))
        {
            Console.WriteLine("[Notifications-Middleware] Skipping authorization for swagger endpoints");
            await _next(context);
            return;
        }

        // Always try to extract user from token if present
        try
        {
            var authHeader = context.Request.Headers["Authorization"].FirstOrDefault();
            if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer "))
            {
                var token = authHeader.Substring("Bearer ".Length).Trim();
                Console.WriteLine($"[Notifications-Middleware] Token found: {token.Substring(0, Math.Min(20, token.Length))}...");

                var userId = await tokenService.ValidateToken(token);
                if (userId != null)
                {
                    Console.WriteLine($"[Notifications-Middleware] Token valid for userId: {userId}");

                    // Create a lightweight User object with the extracted ID
                    var user = new User(userId.Value, "", "");
                    context.Items["User"] = user;
                }
                else
                {
                    Console.WriteLine("[Notifications-Middleware] Token validation failed");
                }
            }
            else
            {
                Console.WriteLine("[Notifications-Middleware] No valid authorization header found");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Notifications-Middleware] Error in authorization: {ex.Message}");
        }

        await _next(context);
    }
}
