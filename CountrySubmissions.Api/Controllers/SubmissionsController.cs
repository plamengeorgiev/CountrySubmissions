using CountrySubmissions.Api.Auth;
using CountrySubmissions.Api.Contracts;
using CountrySubmissions.Api.Domain;
using CountrySubmissions.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CountrySubmissions.Api.Controllers;

[ApiController]
[Route("api/submissions")]
public class SubmissionsController(SubmissionService service) : ControllerBase
{
    private const string Editor = nameof(UserRole.Editor);
    private const string Reviewer = nameof(UserRole.Reviewer);
    private int UserId => User.GetUserId();

    [HttpPost, Authorize(Roles = Editor)]
    public async Task<ActionResult<SubmissionResponse>> Create(CreateSubmissionRequest request)
    {
        var result = await service.CreateAsync(UserId, request.Title);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpGet]
    public Task<List<SubmissionResponse>> List() => service.ListAsync(UserId);

    [HttpGet("{id:guid}")]
    public Task<SubmissionResponse> Get(Guid id) => service.GetAsync(UserId, id);

    [HttpPut("{id:guid}/document"), Authorize(Roles = Editor)]
    public async Task<ActionResult<SubmissionResponse>> Upload(Guid id, IFormFile file)
    {
        if (file.Length > DocumentValidator.MaxBytes)
            throw new InvalidInputException("The file is larger than 10 MB.");

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        return await service.UploadAsync(UserId, id, Path.GetFileName(file.FileName), stream.ToArray());
    }

    [HttpGet("{id:guid}/document"), Authorize(Roles = Editor)]
    public async Task<IActionResult> DownloadDraft(Guid id) =>
        Download(await service.GetDraftAsync(UserId, id));

    [HttpPost("{id:guid}/decision/submit"), Authorize(Roles = Editor)]
    public Task<SubmissionResponse> Submit(Guid id, SubmitDecisionRequest request) =>
        service.SubmitAsync(UserId, id, request.ReviewerId);

    [HttpPost("{id:guid}/decision/approve"), Authorize(Roles = Reviewer)]
    public Task<SubmissionResponse> Approve(Guid id, ApproveRequest request) =>
        service.ApproveAsync(UserId, id, request.SnapshotNumber, request.Comment);

    [HttpPost("{id:guid}/decision/return"), Authorize(Roles = Reviewer)]
    public Task<SubmissionResponse> Return(Guid id, ReturnRequest request) =>
        service.ReturnAsync(UserId, id, request.SnapshotNumber, request.Comment);

    [HttpPost("{id:guid}/distribution/complete"), Authorize(Roles = Editor)]
    public Task<SubmissionResponse> Complete(Guid id, CompleteDistributionRequest request) =>
        service.CompleteAsync(UserId, id, request.RecipientId);

    [HttpGet("{id:guid}/snapshots")]
    public Task<List<SnapshotResponse>> Snapshots(Guid id) => service.ListSnapshotsAsync(UserId, id);

    [HttpGet("{id:guid}/snapshots/{number:int}/content")]
    public async Task<IActionResult> DownloadSnapshot(Guid id, int number) =>
        Download(await service.GetSnapshotAsync(UserId, id, number));

    [HttpGet("{id:guid}/audit")]
    public Task<List<AuditResponse>> Audit(Guid id) => service.ListAuditAsync(UserId, id);

    private FileContentResult Download(FileDownload file)
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }
}