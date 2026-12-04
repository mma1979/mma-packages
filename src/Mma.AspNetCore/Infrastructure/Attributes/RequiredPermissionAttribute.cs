using Mma.Core.Enums;

namespace Mma.AspNetCore.Infrastructure.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public class RequiredPermissionAttribute : Attribute
{
    public string[] Permissions { get; }
    public PermissionMatchMode MatchMode { get; }

    public RequiredPermissionAttribute(params string[] permissions)
        : this(PermissionMatchMode.All, permissions)
    {
    }

    public RequiredPermissionAttribute(PermissionMatchMode matchMode, params string[] permissions)
    {
        MatchMode = matchMode;
        Permissions = permissions ?? [];
    }
}

/// <summary>
/// Explicitly marks an endpoint as requiring authentication without a specific ACL permission
/// (e.g., GET /AccessControl/me or POST /Account/logout).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class AuthenticatedOnlyAttribute : Attribute
{
}
