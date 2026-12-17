using System.ComponentModel.DataAnnotations;

namespace DZarsky.TS3Viewer2.Domain.Server.Dto;

public class MessageDto
{
    [Required(AllowEmptyStrings = false)]
    [StringLength(1024)]
    public string Message { get; init; } = string.Empty;
}
