using System.ComponentModel.DataAnnotations;

namespace DZarsky.TS3Viewer2.Domain.AudioBot.Dto;

public class VolumeDto
{
    [Range(0, 100)]
    public float Volume { get; set; }
}
