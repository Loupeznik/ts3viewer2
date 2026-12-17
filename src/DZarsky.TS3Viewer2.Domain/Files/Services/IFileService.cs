using DZarsky.TS3Viewer2.Domain.Files.Dto;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;

namespace DZarsky.TS3Viewer2.Domain.Files.Services;

public interface IFileService
{
    public ApiResult<List<FileDto>> GetFiles();

    public Task<ApiResult<AddFilesResultDto>> AddFiles(IReadOnlyCollection<UploadedFile> files);

    public ApiResult DeleteFile(string? fullFileName);

    public ApiResult RenameFile(string? fullFileName, string? newFileName);
}
