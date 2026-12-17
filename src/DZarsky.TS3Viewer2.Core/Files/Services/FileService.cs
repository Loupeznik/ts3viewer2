using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DZarsky.TS3Viewer2.Domain.Files.Configuration;
using DZarsky.TS3Viewer2.Domain.Files.Constants;
using DZarsky.TS3Viewer2.Domain.Files.Dto;
using DZarsky.TS3Viewer2.Domain.Files.Services;
using DZarsky.TS3Viewer2.Domain.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using HeyRed.Mime;
using Serilog;

namespace DZarsky.TS3Viewer2.Core.Files.Services;

public sealed partial class FileService : IFileService
{
    private const string InvalidNewFileNameMessage =
        "The new name must be a plain file name with an allowed audio extension, e.g. song.mp3";

    private static readonly SemaphoreSlim UploadLock = new(1, 1);

    private readonly FileConfig _fileConfig;
    private readonly ILogger _logger;

    public FileService(FileConfig fileConfig, ILogger logger)
    {
        _fileConfig = fileConfig;
        _logger = logger;
    }

    private string BasePath => Path.GetFullPath(_fileConfig.BasePath!);

    public async Task<ApiResult<AddFilesResultDto>> AddFiles(IReadOnlyCollection<UploadedFile> files)
    {
        var result = new AddFilesResultDto();

        if (files.Count == 0)
        {
            return result.ToApiResult(false, ReasonCodes.NullArgumentException, nameof(files));
        }

        await UploadLock.WaitAsync();

        try
        {
            return await StoreFiles(files, result);
        }
        finally
        {
            UploadLock.Release();
        }
    }

    private async Task<ApiResult<AddFilesResultDto>> StoreFiles(IReadOnlyCollection<UploadedFile> files, AddFilesResultDto result)
    {
        Directory.CreateDirectory(BasePath);

        var usedBytes = new DirectoryInfo(BasePath).EnumerateFiles().Sum(x => x.Length);
        var quotaBytes = _fileConfig.MaxTotalSizeMb * 1024 * 1024;

        foreach (var file in files)
        {
            if (usedBytes + file.Content.Length > quotaBytes)
            {
                _logger.Warning("Upload of {FileName} rejected, the files directory reached its quota", file.FileName);
                result.Failed.Add(file.FileName);
                continue;
            }

            var fileName = ConvertFileName(file.FileName);

            if (!TryGetFilePath(fileName, out var filePath) ||
                !FileConstants.AllowedExtensions.Contains(Path.GetExtension(fileName)) ||
                !FileConstants.AllowedMimeTypes.Contains(GuessMimeType(file.Content)))
            {
                result.Failed.Add(file.FileName);
                continue;
            }

            var created = false;

            try
            {
                await using (var stream = new FileStream(filePath, FileMode.CreateNew))
                {
                    created = true;
                    await file.Content.CopyToAsync(stream);
                }

                usedBytes += file.Content.Length;
                result.Successful.Add(fileName);
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Could not store uploaded file {FileName}", fileName);
                result.Failed.Add(file.FileName);

                if (created)
                {
                    File.Delete(filePath);
                }
            }
        }

        return result.ToApiResult();
    }

    public ApiResult DeleteFile(string? fullFileName)
    {
        if (!TryGetFilePath(fullFileName, out var filePath))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InvalidArgument, "Invalid file name");
        }

        if (!File.Exists(filePath))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.NotFound);
        }

        try
        {
            File.Delete(filePath);
            return ApiResultExtensions.ToApiResult();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not delete file {FilePath}", filePath);
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InternalServerError);
        }
    }

    public ApiResult RenameFile(string? fullFileName, string? newFileName)
    {
        if (string.IsNullOrWhiteSpace(newFileName) || newFileName != Path.GetFileName(newFileName))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InvalidArgument, InvalidNewFileNameMessage);
        }

        if (!TryGetFilePath(fullFileName, out var filePath) ||
            !TryGetFilePath(ConvertFileName(newFileName), out var newFilePath) ||
            !FileConstants.AllowedExtensions.Contains(Path.GetExtension(newFilePath)))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InvalidArgument, InvalidNewFileNameMessage);
        }

        if (!File.Exists(filePath))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.NotFound);
        }

        if (File.Exists(newFilePath))
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.Conflict, "A file with this name already exists");
        }

        try
        {
            File.Move(filePath, newFilePath);
            return ApiResultExtensions.ToApiResult();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not rename file {FilePath} to {NewFilePath}", filePath, newFilePath);
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InternalServerError);
        }
    }

    public ApiResult<List<FileDto>> GetFiles()
    {
        if (!Directory.Exists(BasePath))
        {
            return new List<FileDto>().ToApiResult();
        }

        return Directory.EnumerateFiles(BasePath)
            .Select(file => new FileDto
            {
                FullName = Path.GetFileName(file),
                Name = Path.GetFileNameWithoutExtension(file)
            })
            .OrderBy(x => x.FullName, StringComparer.Ordinal)
            .ToList()
            .ToApiResult();
    }

    /// <summary>
    /// Accepts only plain file names and resolves them inside the base directory, so callers can never escape it
    /// </summary>
    private bool TryGetFilePath(string? fileName, out string filePath)
    {
        filePath = string.Empty;

        if (string.IsNullOrWhiteSpace(fileName) ||
            fileName != Path.GetFileName(fileName) ||
            fileName is "." or ".." ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return false;
        }

        var basePath = BasePath;
        var fullPath = Path.GetFullPath(Path.Combine(basePath, fileName));

        if (!string.Equals(Path.GetDirectoryName(fullPath), basePath.TrimEnd(Path.DirectorySeparatorChar), StringComparison.Ordinal))
        {
            return false;
        }

        filePath = fullPath;
        return true;
    }

    private static string GuessMimeType(Stream stream)
    {
        var mimeType = MimeGuesser.GuessMimeType(stream);

        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        return mimeType;
    }

    private static string ConvertFileName(string fileName)
    {
        var normalizedString = Path.GetFileName(fileName).Normalize(NormalizationForm.FormD);
        var asciiString = new string(normalizedString
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray());

        return InvalidFileNameCharacters().Replace(asciiString, "_").Trim('.').ToLowerInvariant();
    }

    [GeneratedRegex(@"[^a-zA-Z0-9\.]+")]
    private static partial Regex InvalidFileNameCharacters();
}
