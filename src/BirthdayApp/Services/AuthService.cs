using AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using Microsoft.AspNetCore.Identity;

namespace BirthdayApp.Services
{
    public class AuthService : IAuthService
    {
        // One message for every failed login, so the response never tells whether the email exists.
        public const string InvalidCredentials = "Invalid email or password.";
        // One message for every refused code, so verify never tells whether the email exists or is confirmed.
        public const string InvalidCode = "Invalid or expired code.";

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IPasswordHasher<ApplicationUser> _passwordHasher;
        private readonly ITokenService _tokenService;
        private readonly IVerificationCodeService _codes;
        private readonly IMapper _mapper;

        public AuthService(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
            IPasswordHasher<ApplicationUser> passwordHasher, ITokenService tokenService, IVerificationCodeService codes, IMapper mapper)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
            _codes = codes;
            _mapper = mapper;
        }

        public async Task RegisterAsync(RegisterDTO registerDTO)
        {
            var user = _mapper.Map<ApplicationUser>(registerDTO);
            var result = await _userManager.CreateAsync(user, registerDTO.Password);
            if (result.Succeeded)
            {
                await _codes.SendCodeAsync(user);
                return;
            }

            // A taken email gets the same answer as a success, so the response can't be used to find out who has
            // an account. (Response time can still differ, because emails are sent during the request.)
            var errors = result.Errors.Where(e => !IsTakenEmail(e.Code)).ToList();
            if (errors.Count > 0)
            {
                throw new ValidationFailedException(ToFieldErrors(errors));
            }

            await HandleTakenAddressAsync(registerDTO);
        }

        /// <summary>
        /// Confirmed owner → "you already have an account" email, nothing changes.
        /// Unconfirmed → nobody has proven they own the address yet, so the newest registration's password
        /// replaces the old one and a code is sent. Verify needs that password, so whoever registered first
        /// can't end up with the account.
        /// </summary>
        private async Task HandleTakenAddressAsync(RegisterDTO registerDTO)
        {
            var owner = await _userManager.FindByEmailAsync(registerDTO.Email);
            if (owner is null)
            {
                return;
            }

            if (owner.EmailConfirmed)
            {
                await _codes.SendAccountExistsAsync(owner);
                return;
            }

            await ReplacePasswordAsync(owner, registerDTO.Password);
            await _codes.SendCodeAsync(owner);
        }

        private async Task ReplacePasswordAsync(ApplicationUser user, string password)
        {
            var result = await _userManager.RemovePasswordAsync(user);
            if (result.Succeeded)
            {
                result = await _userManager.AddPasswordAsync(user, password);
            }
            if (!result.Succeeded)
            {
                throw new ValidationFailedException(ToFieldErrors(result.Errors));
            }
        }

        public async Task<string> VerifyEmailAsync(VerifyEmailDTO verifyDTO)
        {
            // Every path costs two hash checks (password + code), so response times look alike.
            var user = await _userManager.FindByEmailAsync(verifyDTO.Email);
            if (user is null || user.EmailConfirmed || await _userManager.IsLockedOutAsync(user))
            {
                DummyPasswordHash.Verify(_passwordHasher, verifyDTO.Password);
                DummyPasswordHash.Verify(_passwordHasher, verifyDTO.Code);
                throw new BadRequestException(InvalidCode);
            }

            // Only the person who knows the account's password AND has the emailed code can confirm it.
            var passwordMatches = await _userManager.CheckPasswordAsync(user, verifyDTO.Password);
            if (!passwordMatches)
            {
                DummyPasswordHash.Verify(_passwordHasher, verifyDTO.Code);
            }
            if (!passwordMatches || !await _codes.VerifyAsync(user, verifyDTO.Code))
            {
                // Identity's failure counter survives a resend: 5 failures lock the user (limits in Program.cs).
                await _userManager.AccessFailedAsync(user);
                throw new BadRequestException(InvalidCode);
            }

            await _userManager.ResetAccessFailedCountAsync(user);
            user.EmailConfirmed = true;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                throw new ValidationFailedException(ToFieldErrors(result.Errors));
            }

            return _tokenService.CreateToken(user);
        }

        // Always "done" for the caller; only an existing, unconfirmed user gets an email.
        public async Task ResendCodeAsync(ResendCodeDTO resendDTO)
        {
            var user = await _userManager.FindByEmailAsync(resendDTO.Email);
            if (user is { EmailConfirmed: false })
            {
                await _codes.SendCodeAsync(user);
            }
        }

        // The user name is the email, so a taken user name is a taken email too.
        private static bool IsTakenEmail(string code) =>
            code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName);

        /// <summary>
        /// Keys Identity errors by the request field they belong to, so the client can show them next to it.
        /// </summary>
        private static Dictionary<string, string[]> ToFieldErrors(IEnumerable<IdentityError> errors) =>
            errors
                .GroupBy(e => FieldOf(e.Code))
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

        // The user name is the email, so user name errors are email errors.
        private static string FieldOf(string code) => code switch
        {
            nameof(IdentityErrorDescriber.InvalidEmail) or nameof(IdentityErrorDescriber.InvalidUserName)
                => nameof(RegisterDTO.Email),
            _ when code.StartsWith("Password") => nameof(RegisterDTO.Password),
            _ => code
        };

        public async Task<string> LoginAsync(LoginDTO loginDTO)
        {
            var user = await _userManager.FindByEmailAsync(loginDTO.Email);
            if (user is null)
            {
                DummyPasswordHash.Verify(_passwordHasher, loginDTO.Password);
                throw new UnauthorizedException(InvalidCredentials);
            }

            // Counts failures; after too many the account is locked (limits in Program.cs).
            var result = await _signInManager.CheckPasswordSignInAsync(user, loginDTO.Password, lockoutOnFailure: true);
            if (!result.Succeeded)
            {
                // A locked-out or not-allowed (email not confirmed) user is refused before the password is hashed.
                if (result.IsLockedOut || result.IsNotAllowed)
                {
                    DummyPasswordHash.Verify(_passwordHasher, loginDTO.Password);
                }
                throw new UnauthorizedException(InvalidCredentials);
            }

            return _tokenService.CreateToken(user);
        }
    }
}
