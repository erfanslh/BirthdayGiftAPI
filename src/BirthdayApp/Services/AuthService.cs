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

        private static readonly ApplicationUser DummyUser = new();
        // A real hash of a random password, made once with Identity's default hasher (same cost as user hashes).
        private static readonly string DummyHash =
            new PasswordHasher<ApplicationUser>().HashPassword(DummyUser, Guid.NewGuid().ToString());

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IPasswordHasher<ApplicationUser> _passwordHasher;
        private readonly ITokenService _tokenService;
        private readonly IMapper _mapper;

        public AuthService(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
            IPasswordHasher<ApplicationUser> passwordHasher, ITokenService tokenService, IMapper mapper)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
            _mapper = mapper;
        }

        public async Task RegisterAsync(RegisterDTO registerDTO)
        {
            var user = _mapper.Map<ApplicationUser>(registerDTO);
            var result = await _userManager.CreateAsync(user, registerDTO.Password);
            if (result.Succeeded)
            {
                return;
            }

            // A taken email answers like a success, so register can't be used to find out who has an account.
            var errors = result.Errors.Where(e => !IsTakenEmail(e.Code)).ToList();
            if (errors.Count > 0)
            {
                throw new ValidationFailedException(ToFieldErrors(errors));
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
                SpendPasswordCheckTime(loginDTO.Password);
                throw new UnauthorizedException(InvalidCredentials);
            }

            // Counts failures; after too many the account is locked (limits in Program.cs).
            var result = await _signInManager.CheckPasswordSignInAsync(user, loginDTO.Password, lockoutOnFailure: true);
            if (!result.Succeeded)
            {
                // A locked-out (or not-allowed) user is refused before the password is hashed.
                if (result.IsLockedOut || result.IsNotAllowed)
                {
                    SpendPasswordCheckTime(loginDTO.Password);
                }
                throw new UnauthorizedException(InvalidCredentials);
            }

            return _tokenService.CreateToken(user);
        }

        /// <summary>
        /// Checking a password is slow on purpose. When Identity skips that check (unknown email, locked out),
        /// we verify against a dummy hash instead, so response times don't reveal which case it was.
        /// </summary>
        private void SpendPasswordCheckTime(string password)
        {
            _passwordHasher.VerifyHashedPassword(DummyUser, DummyHash, password);
        }
    }
}
