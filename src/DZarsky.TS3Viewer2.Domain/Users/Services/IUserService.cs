using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Users.Dto;
using DZarsky.TS3Viewer2.Domain.Users.General;
using DZarsky.TS3Viewer2.Domain.Users.Models;

namespace DZarsky.TS3Viewer2.Domain.Users.Services;

public interface IUserService
{
    /// <summary>
    /// Sends a one-time registration code to the connected TeamSpeak client owning the given unique ID
    /// </summary>
    public Task<ApiResult> RequestRegistrationCode(string login);

    public Task<ApiResult> AddUser(UserDto user, ApiCaller caller);

    public Task<ValidateCredentialsResult> ValidateCredentials(UserDto credentials);

    public Task<User?> GetActiveUser(string login, CancellationToken cancellationToken = default);

    public Task<ApiResult<List<UserInfoDto>>> GetUsers(bool onlyActive);

    public Task<ApiResult<UserInfoDto>> UpdateUser(int id, UserInfoDto user, ApiCaller caller);

    public Task<ApiResult> DeleteUser(int id, ApiCaller caller);
}
