namespace DZarsky.TS3Viewer2.Domain.Files.Dto;

public sealed record UploadedFile(string FileName, Stream Content);
