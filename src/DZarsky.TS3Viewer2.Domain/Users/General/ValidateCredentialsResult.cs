using DZarsky.TS3Viewer2.Domain.Users.Models;

namespace DZarsky.TS3Viewer2.Domain.Users.General;

public sealed record ValidateCredentialsResult(User? User)
{
    public bool IsValid => User is not null;
}
