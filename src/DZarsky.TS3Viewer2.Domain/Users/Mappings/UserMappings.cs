using DZarsky.TS3Viewer2.Domain.Users.Dto;
using DZarsky.TS3Viewer2.Domain.Users.Models;

namespace DZarsky.TS3Viewer2.Domain.Users.Mappings;

public static class UserMappings
{
    public static UserInfoDto ToInfoDto(this User user) => new()
    {
        Id = user.Id,
        Login = user.Login,
        Type = user.Type,
        IsActive = user.IsActive,
        Roles = user.Roles
            .Select(role => new UserRoleDto { Id = role.Id, Permission = role.Permission })
            .ToList()
    };
}
