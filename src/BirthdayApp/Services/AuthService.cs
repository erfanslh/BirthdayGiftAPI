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
        // One message for every refused Google sign-in (bad token, unverified email, locked out).
        public const string InvalidGoogleSignIn = "Google sign-in failed.";
        // Identity's name for the external login provider, stored in AspNetUserLogins.
        public const string GoogleProvider = "Google";

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IPasswordHasher<ApplicationUser> _passwordHasher;
        private readonly ITokenService _tokenService;
        private readonly IVerificationCodeService _codes;
        private readonly IGoogleTokenValidator _google;
        private readonly IMapper _mapper;

        public AuthService(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
            IPasswordHasher<ApplicationUser> passwordHasher, ITokenService tokenService, IVerificationCodeService codes,
            IGoogleTokenValidator google, IMapper mapper)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
            _codes = codes;
            _google = google;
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

        public async Task<string> GoogleSignInAsync(GoogleSignInDTO googleDTO)
        {
            var google = await _google.ValidateAsync(googleDTO.IdToken);
            // Only an email Google has verified may create an account or be linked to one.
            if (google is not { EmailVerified: true })
            {
                throw new UnauthorizedException(InvalidGoogleSignIn);
            }

            // The Google id never changes, so an already linked account is found even if the Google email changed.
            var linked = await _userManager.FindByLoginAsync(GoogleProvider, google.Subject);
            var user = linked ?? await _userManager.FindByEmailAsync(google.Email);

            // Checked before anything is changed: a refused request leaves the account as it was.
            if (user is not null && await _userManager.IsLockedOutAsync(user))
            {
                throw new UnauthorizedException(InvalidGoogleSignIn);
            }

            if (linked is null)
            {
                user = await LinkGoogleAsync(user, google);
            }

            return _tokenService.CreateToken(user!);
        }

        /// <summary>
        /// Links Google to the account with the same email, or creates a new account (confirmed, no password, no birthday,
        /// names from Google).
        /// An unconfirmed account's password was never proven by anyone, so it is removed: only the Google owner gets in.
        /// </summary>
        private async Task<ApplicationUser> LinkGoogleAsync(ApplicationUser? user, GoogleUser google)
        {
            if (user is null)
            {
                user = new ApplicationUser
                {
                    UserName = google.Email,
                    Email = google.Email,
                    // Missing names stay empty (never the email, friends would see it); the profile asks for them.
                    FirstName = google.GivenName ?? string.Empty,
                    LastName = google.FamilyName ?? string.Empty,
                    EmailConfirmed = true
                };
                ThrowIfFailed(await _userManager.CreateAsync(user));
            }
            else if (!user.EmailConfirmed)
            {
                ThrowIfFailed(await _userManager.RemovePasswordAsync(user));
                user.EmailConfirmed = true;
                ThrowIfFailed(await _userManager.UpdateAsync(user));
            }

            ThrowIfFailed(await _userManager.AddLoginAsync(user, new UserLoginInfo(GoogleProvider, google.Subject, GoogleProvider)));
            return user;
        }

        private static void ThrowIfFailed(IdentityResult result)
        {
            if (!result.Succeeded)
            {
                throw new ValidationFailedException(ToFieldErrors(result.Errors));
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
