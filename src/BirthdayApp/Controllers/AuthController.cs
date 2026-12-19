using BirthdayApp.DTO;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace BirthdayApp.Controllers
{
    [Route("api/auth")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [AllowAnonymous]
        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterDTO registerDTO)
        {
            await _authService.RegisterAsync(registerDTO);
            return NoContent();
        }

        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDTO loginDTO)
        {
            var token = await _authService.LoginAsync(loginDTO);
            return Ok(new { token });
        }

        [AllowAnonymous]
        [HttpPost("verify")]
        public async Task<IActionResult> Verify(VerifyEmailDTO verifyDTO)
        {
            var token = await _authService.VerifyEmailAsync(verifyDTO);
            return Ok(new { token });
        }

        [AllowAnonymous]
        [HttpPost("resend")]
        public async Task<IActionResult> Resend(ResendCodeDTO resendDTO)
        {
            await _authService.ResendCodeAsync(resendDTO);
            return NoContent();
        }

        [HttpGet("me")]
        public IActionResult GetProfile()
        {
            var email = User.FindFirstValue(ClaimTypes.Email);

            return Ok(new { Email = email });
        }
    }
}
