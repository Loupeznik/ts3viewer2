using System.ComponentModel.DataAnnotations;

namespace DZarsky.TS3Viewer2.Domain.Server.Dto;

public class PokeDto
{
    [Required(AllowEmptyStrings = false)]
    [StringLength(100)]
    public string Message { get; init; } = string.Empty;
}
