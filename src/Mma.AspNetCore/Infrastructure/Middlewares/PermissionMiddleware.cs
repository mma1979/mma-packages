using System.Reflection;
using Mma.Core.Enums;

namespace Mma.AspNetCore.Infrastructure.Middlewares;

public class PermissionMiddleware
{
    private readonly RequestDelegate _next;

    public PermissionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task Invoke(HttpContext context)
    {
        var endpoint = context.GetEndpoint();
        var actionDescriptor = endpoint?.Metadata?.GetMetadata<ControllerActionDescriptor>();

        // Non-MVC endpoints (Swagger, Scalar, health checks, SignalR, static files) must pass through
        if (actionDescriptor == null)
        {
            await _next(context);
            return;
        }

        // Respect [AllowAnonymous] at both method and controller levels
        if (endpoint?.Metadata?.GetMetadata<IAllowAnonymous>() != null)
        {
            await _next(context);
            return;
        }

        var userIdStr = context.User.FindFirst("Id")?.Value;
        if (!Guid.TryParse(userIdStr, out var userGuid) || userGuid == Guid.Empty)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { IsSuccess = false, StatusCode = 401, Messages = new[] { "Unauthorized" } });
            return;
        }

        // Explicit [AuthenticatedOnly] opt-in (authenticated without specific ACL permission)
        var isAuthenticatedOnly = actionDescriptor.MethodInfo.GetCustomAttribute<AuthenticatedOnlyAttribute>(true) != null
            || actionDescriptor.ControllerTypeInfo.GetCustomAttribute<AuthenticatedOnlyAttribute>(true) != null;

        if (isAuthenticatedOnly)
        {
            await _next(context);
            return;
        }

        // Collect [RequiredPermission] attributes from method first, then controller
        var permissionAttributes = actionDescriptor.MethodInfo
            .GetCustomAttributes<RequiredPermissionAttribute>(true)
            .ToList();

        if (permissionAttributes.Count == 0)
        {
            permissionAttributes = actionDescriptor.ControllerTypeInfo
                .GetCustomAttributes<RequiredPermissionAttribute>(true)
                .ToList();
        }

        var resourceAttr = actionDescriptor.ControllerTypeInfo.GetCustomAttribute<ResourceAttribute>();
        var resource = resourceAttr?.Name
            ?? context.GetRouteValue("controller")?.ToString()?.ToLowerInvariant()
            ?? string.Empty;

        var auditService = context.RequestServices.GetRequiredService<PermissionAuditService>();
        var ipAddress = context.Connection.RemoteIpAddress?.ToString();
        var userAgent = context.Request.Headers.UserAgent.ToString();

        // Fail-closed: authenticated endpoints without [RequiredPermission] or [AuthenticatedOnly] are denied
        if (permissionAttributes.Count == 0)
        {
            auditService.EnqueueAudit(userGuid, resource, "UNSPECIFIED", false, "MissingPermissionAttribute", ipAddress, userAgent);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { IsSuccess = false, StatusCode = 403, Messages = new[] { "Permission_Denied" } });
            return;
        }

        var permissionService = context.RequestServices.GetRequiredService<PermissionService>();
        var resourceInstanceId = context.GetRouteValue("id")?.ToString();

        // Evaluate all attribute groups (each attribute's MatchMode is honored; all attributes must pass)
        PermissionEvaluationResult finalResult = null;
        var allRequiredPermissions = new List<string>();

        foreach (var attr in permissionAttributes)
        {
            allRequiredPermissions.AddRange(attr.Permissions);
            finalResult = await permissionService.EvaluateAsync(
                userGuid,
                resource,
                attr.Permissions,
                attr.MatchMode,
                resourceInstanceId);

            if (!finalResult.IsAllowed)
            {
                break;
            }
        }

        var isGranted = finalResult?.IsAllowed == true;
        var reason = finalResult?.DecisionReason ?? "ImplicitDeny";

        // Non-blocking audit enqueue (covers both allowed, denied, and SuperAdmin actions)
        auditService.EnqueueAudit(userGuid, resource, string.Join(",", allRequiredPermissions), isGranted, reason, ipAddress, userAgent);

        if (isGranted)
        {
            await _next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { IsSuccess = false, StatusCode = 403, Messages = new[] { "Permission_Denied" } });
    }
}
