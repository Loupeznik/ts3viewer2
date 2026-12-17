using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Users.Models;

namespace DZarsky.TS3Viewer2.Domain.Users.General;

/// <summary>
/// The authenticated identity on whose behalf a user management operation runs
/// </summary>
public sealed record ApiCaller(string Role, IReadOnlySet<Permission> Permissions)
{
    public bool IsApp => Role == ApiRole.App;

    public bool IsSuperAdmin => Permissions.Contains(Permission.SuperAdmin);

    public bool CanManageUsers => IsSuperAdmin || Permissions.Contains(Permission.ApiUserAdmin);

    /// <summary>
    /// A SuperAdmin may grant or revoke anything, everybody else only the permissions they hold themselves
    /// </summary>
    public bool CanGrant(Permission permission) =>
        IsSuperAdmin || (permission != Permission.SuperAdmin && Permissions.Contains(permission));
}
