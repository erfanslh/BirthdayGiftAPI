using AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using Microsoft.AspNetCore.Identity;

namespace BirthdayApp.Services
{
    public class AuthService : IAuthService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ITokenService _tokenService;
        private readonly IMapper _mapper;

        public AuthService(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
            ITokenService tokenService, IMapper mapper)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _tokenService = tokenService;
            _mapper = mapper;
        }

        public async Task RegisterAsync(RegisterDTO registerDTO)
        {
            var user = _mapper.Map<ApplicationUser>(registerDTO);
            var result = await _userManager.CreateAsync(user, registerDTO.Password);
            if (!result.Succeeded)
            {
                throw new ValidationFailedException(ToFieldErrors(result.Errors));
            }
        }

        /// <summary>
        /// Keys Identity errors by the request field they belong to, so the client can show them next to it.
        /// The user name is the email, so user name errors are email errors; a duplicate email is reported once.
        /// </summary>
        private static Dictionary<string, string[]> ToFieldErrors(IEnumerable<IdentityError> errors)
        {
            var list = errors.ToList();
            if (list.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
            {
                list.RemoveAll(e => e.Code == nameof(IdentityErrorDescriber.DuplicateUserName));
            }

            return list
                .GroupBy(e => FieldOf(e.Code))
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
        }

        private static string FieldOf(string code) => code switch
        {
            nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.InvalidEmail)
                or nameof(IdentityErrorDescriber.DuplicateUserName) or nameof(IdentityErrorDescriber.InvalidUserName)
                => nameof(RegisterDTO.Email),
            _ when code.StartsWith("Password") => nameof(RegisterDTO.Password),
            _ => code
        };

        public async Task<string> LoginAsync(LoginDTO loginDTO)
        {
            var user = await _userManager.FindByEmailAsync(loginDTO.Email)
                ?? throw new UnauthorizedException("Invalid Email/Password or User does not exist");

            var result = await _signInManager.CheckPasswordSignInAsync(user, loginDTO.Password, lockoutOnFailure: false);
            if (!result.Succeeded)
            {
                throw new UnauthorizedException("Invalid Email/Password");
            }

            return _tokenService.CreateToken(user);
        }
    }
}
