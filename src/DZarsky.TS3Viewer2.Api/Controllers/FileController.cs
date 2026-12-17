using DZarsky.TS3Viewer2.Api.Common;
using DZarsky.TS3Viewer2.Domain.Files.Constants;
using DZarsky.TS3Viewer2.Domain.Files.Dto;
using DZarsky.TS3Viewer2.Domain.Files.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DZarsky.TS3Viewer2.Api.Controllers;

[Route($"{BaseUrl}/files")]
public class FileController : ApiControllerBase
{
    private const long MaxRequestSize = FileConstants.MaxFileSize * FileConstants.MaxFilesPerUpload;

    private readonly IFileService _fileService;

    public FileController(IFileService fileService) => _fileService = fileService;

    [ProducesResponseType(StatusCodes.Status200OK)]
    [HttpGet]
    [Authorize(Policy = EndpointPolicyConstants.AppAuthorizationPolicy)]
    public ActionResult<List<FileDto>> GetFiles() => ApiResultToActionResult(_fileService.GetFiles());

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [HttpPost]
    [Authorize(Policy = EndpointPolicyConstants.AppAuthorizationPolicy)]
    [EnableRateLimiting(EndpointPolicyConstants.UploadRateLimitPolicy)]
    [RequestSizeLimit(MaxRequestSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestSize)]
    public async Task<ActionResult<AddFilesResultDto>> AddFiles(IList<IFormFile> files)
    {
        if (files.Count > FileConstants.MaxFilesPerUpload)
        {
            return Problem(detail: $"At most {FileConstants.MaxFilesPerUpload} files can be uploaded at once",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var streams = new List<Stream>();

        try
        {
            var uploads = files
                .Where(file => file.Length is > 0 and <= FileConstants.MaxFileSize)
                .Select(file =>
                {
                    var stream = file.OpenReadStream();
                    streams.Add(stream);
                    return new UploadedFile(file.FileName, stream);
                })
                .ToList();

            var result = await _fileService.AddFiles(uploads);

            if (result.Result is not null)
            {
                foreach (var rejected in files.Where(file => file.Length is 0 or > FileConstants.MaxFileSize))
                {
                    result.Result.Failed.Add(rejected.FileName);
                }
            }

            return ApiResultToActionResult(result);
        }
        finally
        {
            foreach (var stream in streams)
            {
                await stream.DisposeAsync();
            }
        }
    }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [HttpDelete("{fullFileName}")]
    [Authorize(Policy = EndpointPolicyConstants.UserAuthorizationPolicy)]
    [Authorize(Policy = EndpointPolicyConstants.AudioBotAdminPolicy)]
    public ActionResult DeleteFile(string fullFileName)
        => ApiResultToActionResult(_fileService.DeleteFile(fullFileName));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [HttpPut("{fullFileName}/rename")]
    [Authorize(Policy = EndpointPolicyConstants.UserAuthorizationPolicy)]
    [Authorize(Policy = EndpointPolicyConstants.AudioBotAdminPolicy)]
    public ActionResult RenameFile(string fullFileName, [FromQuery] string? newFileName)
        => ApiResultToActionResult(_fileService.RenameFile(fullFileName, newFileName));
}
