using System.ComponentModel.DataAnnotations;
using DZarsky.TS3Viewer2.Domain.Users.Models;

namespace DZarsky.TS3Viewer2.Domain.Users.Dto;

public sealed class UserDto
{
    [StringLength(128)]
    public string? Login { get; set; }

    [StringLength(128)]
    public string? Secret { get; set; }

    public IList<Permission> Permissions { get; set; } = new List<Permission>();

    /// <summary>
    /// The one-time code sent to the TeamSpeak client, required for self-registration
    /// </summary>
    [StringLength(16)]
    public string? VerificationCode { get; set; }
}
