using BirthdayApp.DTO;
using BirthdayApp.Options;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace BirthdayApp.Controllers
{
    [Route("api/auth")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly IProfileService _profileService;

        public AuthController(IAuthService authService, IProfileService profileService)
        {
            _authService = authService;
            _profileService = profileService;
        }

        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.AuthPolicy)]
        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterDTO registerDTO)
        {
            await _authService.RegisterAsync(registerDTO);
            return NoContent();
        }

        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.AuthPolicy)]
        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDTO loginDTO)
        {
            var token = await _authService.LoginAsync(loginDTO);
            return Ok(new { token });
        }

        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.AuthPolicy)]
        [HttpPost("verify")]
        public async Task<IActionResult> Verify(VerifyEmailDTO verifyDTO)
        {
            var token = await _authService.VerifyEmailAsync(verifyDTO);
            return Ok(new { token });
        }

        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.AuthPolicy)]
        [HttpPost("resend")]
        public async Task<IActionResult> Resend(ResendCodeDTO resendDTO)
        {
            await _authService.ResendCodeAsync(resendDTO);
            return NoContent();
        }

        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.AuthPolicy)]
        [HttpPost("google")]
        public async Task<IActionResult> Google(GoogleSignInDTO googleDTO)
        {
            var token = await _authService.GoogleSignInAsync(googleDTO);
            return Ok(new { token });
        }

        [HttpGet("me")]
        public async Task<IActionResult> GetProfile()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null)
            {
                return Unauthorized();
            }
            return Ok(await _profileService.GetAsync(userId));
        }
    }
}
