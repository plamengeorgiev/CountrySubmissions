using CountrySubmissions.Api.Auth;
using CountrySubmissions.Api.Contracts;
using CountrySubmissions.Api.Domain;
using CountrySubmissions.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CountrySubmissions.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Roles = nameof(UserRole.Editor))]
public class DirectoryController(SubmissionService service) : ControllerBase
{
    [HttpGet("reviewers")]
    public Task<List<NamedItem>> Reviewers() => service.ListReviewersAsync(User.GetUserId());

    [HttpGet("recipients")]
    public Task<List<NamedItem>> Recipients() => service.ListRecipientsAsync(User.GetUserId());
}