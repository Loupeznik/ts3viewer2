using System.Security.Cryptography;
using System.Text;
using DZarsky.TS3Viewer2.Data.Infrastructure;
using DZarsky.TS3Viewer2.Domain.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Server.Services;
using DZarsky.TS3Viewer2.Domain.Users.Dto;
using DZarsky.TS3Viewer2.Domain.Users.General;
using DZarsky.TS3Viewer2.Domain.Users.Mappings;
using DZarsky.TS3Viewer2.Domain.Users.Models;
using DZarsky.TS3Viewer2.Domain.Users.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace DZarsky.TS3Viewer2.Core.Users.Services;

public sealed class UserService : IUserService
{
    public const int MinPasswordLength = 8;

    private const int MaxCodeAttempts = 5;
    private const string RegistrationCacheKey = "registration:";
    private static readonly TimeSpan RegistrationCodeLifetime = TimeSpan.FromMinutes(10);

    // Verified against when the login does not exist, so unknown and known logins take the same time.
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString());

    private readonly DataContext _dataContext;
    private readonly ITeamSpeakClientService _clientService;
    private readonly IMemoryCache _cache;

    public UserService(DataContext dataContext, ITeamSpeakClientService clientService, IMemoryCache cache)
    {
        _dataContext = dataContext;
        _clientService = clientService;
        _cache = cache;
    }

    public async Task<ApiResult> RequestRegistrationCode(string login)
    {
        if (await LoginExists(login))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.Conflict, "User already exists");
        }

        var challenge = new RegistrationChallenge(RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6"));

        if (!await _clientService.SendPrivateMessage(login, $"Your TS3Viewer registration code is {challenge.Code}"))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.NotFound,
                "No connected TeamSpeak client with this unique ID was found");
        }

        _cache.Set(RegistrationCacheKey + login, challenge, RegistrationCodeLifetime);

        return ApiResultExtensions.ToApiResult();
    }

    public async Task<ApiResult> AddUser(UserDto user, ApiCaller caller)
    {
        if (string.IsNullOrWhiteSpace(user.Login) || string.IsNullOrWhiteSpace(user.Secret))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InvalidArgument, "Login and password are required");
        }

        if (user.Secret.Length < MinPasswordLength)
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InvalidArgument,
                $"Password must be at least {MinPasswordLength} characters long");
        }

        if (!caller.IsApp && !caller.CanManageUsers)
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.Forbidden);
        }

        if (await LoginExists(user.Login))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.Conflict, "User already exists");
        }

        if (caller.IsApp && !ConsumeRegistrationCode(user.Login, user.VerificationCode))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InvalidArgument, "Invalid or expired verification code");
        }

        var isServerAdmin = await _clientService.IsServerAdmin(user.Login);
        IReadOnlyCollection<Permission> permissions;

        if (caller.IsApp)
        {
            permissions = isServerAdmin ? [Permission.SuperAdmin] : [];
        }
        else if (isServerAdmin)
        {
            if (!caller.IsSuperAdmin)
            {
                return ApiResultExtensions.ToApiResult(false, ReasonCodes.Forbidden);
            }

            permissions = [Permission.SuperAdmin];
        }
        else
        {
            permissions = user.Permissions.Distinct().ToList();

            if (!permissions.All(caller.CanGrant))
            {
                return ApiResultExtensions.ToApiResult(false, ReasonCodes.Forbidden);
            }
        }

        var newUser = new User
        {
            Login = user.Login,
            Secret = BCrypt.Net.BCrypt.HashPassword(user.Secret),
            Type = UserType.User,
            IsActive = true,
            Roles = permissions.Select(permission => new UserRole { Permission = permission }).ToList()
        };

        await _dataContext.AddAsync(newUser);

        try
        {
            await _dataContext.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.Conflict, "User already exists");
        }

        return ApiResultExtensions.ToApiResult();
    }

    public async Task<ValidateCredentialsResult> ValidateCredentials(UserDto credentials)
    {
        if (string.IsNullOrWhiteSpace(credentials.Login) || string.IsNullOrWhiteSpace(credentials.Secret))
        {
            return new ValidateCredentialsResult(null);
        }

        var user = await _dataContext
            .Set<User>()
            .Include(x => x.Roles)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Login == credentials.Login);

        if (user is null)
        {
            BCrypt.Net.BCrypt.Verify(credentials.Secret, DummyHash);
            return new ValidateCredentialsResult(null);
        }

        var isValid = user.Type == UserType.User
            ? BCrypt.Net.BCrypt.Verify(credentials.Secret, user.Secret)
            : FixedTimeEquals(credentials.Secret, user.Secret);

        return new ValidateCredentialsResult(isValid && user.IsActive ? user : null);
    }

    public Task<User?> GetActiveUser(string login, CancellationToken cancellationToken = default) =>
        _dataContext
            .Set<User>()
            .Include(x => x.Roles)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Login == login && x.IsActive, cancellationToken);

    public async Task<ApiResult<List<UserInfoDto>>> GetUsers(bool onlyActive)
    {
        var query = _dataContext.Set<User>()
            .Include(x => x.Roles)
            .AsNoTracking();

        if (onlyActive)
        {
            query = query.Where(x => x.IsActive);
        }

        var users = await query.OrderBy(x => x.Id).ToListAsync();

        return users.Select(x => x.ToInfoDto()).ToList().ToApiResult();
    }

    public async Task<ApiResult<UserInfoDto>> UpdateUser(int id, UserInfoDto user, ApiCaller caller)
    {
        if (user.Id is not null && user.Id != id)
        {
            return user.ToApiResult(false, ReasonCodes.InvalidArgument, "User ID does not match the route");
        }

        var dbUser = await _dataContext.Set<User>()
            .Include(x => x.Roles)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (dbUser is null)
        {
            return user.ToApiResult(false, ReasonCodes.NotFound, "User not found");
        }

        var forbiddenReason = await GetManagementRestriction(dbUser, caller);

        if (forbiddenReason is not null)
        {
            return user.ToApiResult(false, ReasonCodes.Forbidden, forbiddenReason);
        }

        var requested = user.Roles.Select(x => x.Permission).ToHashSet();
        var current = dbUser.Roles.Select(x => x.Permission).ToHashSet();

        if (!requested.Except(current).Concat(current.Except(requested)).All(caller.CanGrant))
        {
            return user.ToApiResult(false, ReasonCodes.Forbidden, "Cannot grant or revoke permissions you do not hold");
        }

        foreach (var role in dbUser.Roles.Where(x => !requested.Contains(x.Permission)).ToList())
        {
            dbUser.Roles.Remove(role);
        }

        foreach (var permission in requested.Except(current))
        {
            dbUser.Roles.Add(new UserRole { Permission = permission });
        }

        dbUser.IsActive = user.IsActive;

        await _dataContext.SaveChangesAsync();

        return dbUser.ToInfoDto().ToApiResult();
    }

    public async Task<ApiResult> DeleteUser(int id, ApiCaller caller)
    {
        var user = await _dataContext
            .Set<User>()
            .Include(x => x.Roles)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (user is null)
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.NotFound);
        }

        var forbiddenReason = await GetManagementRestriction(user, caller);

        if (forbiddenReason is not null)
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.Forbidden, forbiddenReason);
        }

        _dataContext.Set<User>().Remove(user);
        await _dataContext.SaveChangesAsync();

        return ApiResultExtensions.ToApiResult();
    }

    private async Task<string?> GetManagementRestriction(User target, ApiCaller caller)
    {
        if (target.Type == UserType.App && !caller.IsSuperAdmin)
        {
            return "Only a SuperAdmin can manage application users";
        }

        if (target.Roles.Any(x => x.Permission == Permission.SuperAdmin) && !caller.IsSuperAdmin)
        {
            return "Only a SuperAdmin can manage SuperAdmin users";
        }

        if (target.Type == UserType.User && await _clientService.IsServerAdmin(target.Login!))
        {
            return "TeamSpeak server admins cannot be modified";
        }

        return null;
    }

    private Task<bool> LoginExists(string login) =>
        _dataContext.Set<User>().AnyAsync(x => x.Login == login);

    private bool ConsumeRegistrationCode(string login, string? code)
    {
        var cacheKey = RegistrationCacheKey + login;

        if (string.IsNullOrWhiteSpace(code) || !_cache.TryGetValue(cacheKey, out RegistrationChallenge? challenge) || challenge is null)
        {
            return false;
        }

        if (FixedTimeEquals(code, challenge.Code))
        {
            _cache.Remove(cacheKey);
            return true;
        }

        if (Interlocked.Increment(ref challenge.FailedAttempts) >= MaxCodeAttempts)
        {
            _cache.Remove(cacheKey);
        }

        return false;
    }

    private static bool FixedTimeEquals(string left, string? right) =>
        right is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right));

    private sealed class RegistrationChallenge(string code)
    {
        public string Code { get; } = code;

        public int FailedAttempts;
    }
}
