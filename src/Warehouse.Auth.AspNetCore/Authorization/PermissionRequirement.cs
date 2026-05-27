using Microsoft.AspNetCore.Authorization;

namespace Warehouse.Auth.AspNetCore.Authorization;

/// <summary>
/// Authorization requirement that demands a specific permission claim.
/// </summary>
public sealed class PermissionRequirement : IAuthorizationRequirement
{
    /// <summary>
    /// Gets the required permission string (e.g., "customers:read").
    /// </summary>
    public string Permission { get; }

    /// <summary>
    /// Initializes a new instance with the specified permission.
    /// </summary>
    public PermissionRequirement(string permission)
    {
        Permission = permission;
    }
}
