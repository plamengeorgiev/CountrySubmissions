using System.Security.Claims;
using CountrySubmissions.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace CountrySubmissions.Api.Controllers;

[ApiController]
[Route("api/me")]
public class MeController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new
    {
        Id = User.GetUserId(),
        Name = User.Identity!.Name,
        Role = User.FindFirstValue(ClaimTypes.Role)
    });
}