using System.ComponentModel.DataAnnotations;

namespace DZarsky.TS3Viewer2.Domain.Users.Dto;

public sealed class RegistrationCodeRequestDto
{
    [Required(AllowEmptyStrings = false)]
    [StringLength(128)]
    public string Login { get; set; } = string.Empty;
}
