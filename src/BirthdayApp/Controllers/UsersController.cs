using BirthdayApp.DTO;
using BirthdayApp.Options;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace BirthdayApp.Controllers
{
    /// <summary>
    /// Users: search for people to add as friends, and the current user's own account
    /// (reading the profile stays on GET /api/auth/me).
    /// </summary>
    [ApiController]
    [Route("api/users")]
    [Authorize]
    public class UsersController : ControllerBase
    {
        private readonly IProfileService _profileService;
        private readonly IUserSearchService _searchService;

        public UsersController(IProfileService profileService, IUserSearchService searchService)
        {
            _profileService = profileService;
            _searchService = searchService;
        }

        // GET /api/users?query=ann&page=1&pageSize=20
        [HttpGet]
        [EnableRateLimiting(RateLimitOptions.SearchPolicy)]
        public async Task<IActionResult> Search([FromQuery] UserSearchQueryDTO search)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null)
            {
                return Unauthorized();
            }
            return Ok(await _searchService.SearchAsync(userId, search));
        }

        [HttpPut("me/profile")]
        public async Task<IActionResult> UpdateMyProfile(UpdateProfileDTO profileDTO)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null)
            {
                return Unauthorized();
            }
            return Ok(await _profileService.UpdateAsync(userId, profileDTO));
        }
    }
}
