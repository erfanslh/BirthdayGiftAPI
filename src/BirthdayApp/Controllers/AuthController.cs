using BirthdayApp.DTO;
using BirthdayApp.Options;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Net.Mime;
using System.Security.Claims;

namespace BirthdayApp.Controllers
{
    [Route("api/auth")]
    [ApiController]
    // Every error below names its type; without this, a bare 401 would be documented as ProblemDetails.
    [ProducesErrorResponseType(typeof(void))]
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
        [Consumes(MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> Register(RegisterDTO registerDTO)
        {
            await _authService.RegisterAsync(registerDTO);
            return NoContent();
        }

        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.AuthPolicy)]
        [HttpPost("login")]
        [Consumes(MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(TokenDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> Login(LoginDTO loginDTO)
        {
            var token = await _authService.LoginAsync(loginDTO);
            return Ok(new TokenDTO { Token = token });
        }

        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.AuthPolicy)]
        [HttpPost("verify")]
        [Consumes(MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(TokenDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        // Invalid input has "errors"; a wrong or expired code is a plain ProblemDetails.
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> Verify(VerifyEmailDTO verifyDTO)
        {
            var token = await _authService.VerifyEmailAsync(verifyDTO);
            return Ok(new TokenDTO { Token = token });
        }

        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.AuthPolicy)]
        [HttpPost("resend")]
        [Consumes(MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> Resend(ResendCodeDTO resendDTO)
        {
            await _authService.ResendCodeAsync(resendDTO);
            return NoContent();
        }

        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.AuthPolicy)]
        [HttpPost("google")]
        [Consumes(MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(TokenDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> Google(GoogleSignInDTO googleDTO)
        {
            var token = await _authService.GoogleSignInAsync(googleDTO);
            return Ok(new TokenDTO { Token = token });
        }

        [HttpGet("me")]
        [ProducesResponseType(typeof(MeDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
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
