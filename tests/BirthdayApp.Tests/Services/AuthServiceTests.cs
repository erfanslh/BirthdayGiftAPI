using AutoMapper;
using AwesomeAssertions;
using BirthdayApp.AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BirthdayApp.Tests.Services
{
    public class AuthServiceTests
    {
        private const string Password = "Test!Pass123";

        private readonly UserManager<ApplicationUser> _userManager = Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(), null, null, null, null, null, null, null, null);
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
        private readonly AuthService _service;

        public AuthServiceTests()
        {
            _signInManager = Substitute.For<SignInManager<ApplicationUser>>(
                _userManager, Substitute.For<IHttpContextAccessor>(),
                Substitute.For<IUserClaimsPrincipalFactory<ApplicationUser>>(), null, null, null, null);
            var mapper = new MapperConfiguration(cfg => cfg.AddProfile<AutoMapperProfile>(), NullLoggerFactory.Instance).CreateMapper();
            _service = new AuthService(_userManager, _signInManager, _tokenService, mapper);
        }

        private static RegisterDTO CreateRegisterDto() => new()
        {
            Name = "New User",
            Email = "new@example.test",
            Password = Password,
            BirthDate = new DateOnly(1990, 1, 1)
        };

        private static LoginDTO CreateLoginDto() => new() { Email = "user@example.test", Password = Password };

        [Fact]
        public async Task RegisterAsync_creates_the_user_with_the_email_as_user_name()
        {
            _userManager.CreateAsync(Arg.Any<ApplicationUser>(), Password).Returns(IdentityResult.Success);

            await _service.RegisterAsync(CreateRegisterDto());

            await _userManager.Received(1).CreateAsync(
                Arg.Is<ApplicationUser>(u => u.UserName == "new@example.test" && u.Email == "new@example.test"), Password);
        }

        [Fact]
        public async Task RegisterAsync_throws_identity_errors_keyed_by_code()
        {
            _userManager.CreateAsync(Arg.Any<ApplicationUser>(), Password).Returns(IdentityResult.Failed(
                new IdentityError { Code = "DuplicateUserName", Description = "Taken." },
                new IdentityError { Code = "PasswordTooShort", Description = "Short." },
                new IdentityError { Code = "PasswordTooShort", Description = "Still short." }));

            var act = () => _service.RegisterAsync(CreateRegisterDto());

            var errors = (await act.Should().ThrowExactlyAsync<ValidationFailedException>()).Which.Errors;
            errors["DuplicateUserName"].Should().Equal("Taken.");
            errors["PasswordTooShort"].Should().Equal("Short.", "Still short.");
        }

        [Fact]
        public async Task LoginAsync_throws_401_for_an_unknown_email()
        {
            _userManager.FindByEmailAsync("user@example.test").Returns((ApplicationUser?)null);

            var act = () => _service.LoginAsync(CreateLoginDto());

            await act.Should().ThrowExactlyAsync<UnauthorizedException>();
            _tokenService.DidNotReceive().CreateToken(Arg.Any<ApplicationUser>());
        }

        [Fact]
        public async Task LoginAsync_throws_401_for_a_wrong_password()
        {
            var user = new ApplicationUser { Id = "user-1", Email = "user@example.test" };
            _userManager.FindByEmailAsync("user@example.test").Returns(user);
            _signInManager.CheckPasswordSignInAsync(user, Password, false).Returns(SignInResult.Failed);

            var act = () => _service.LoginAsync(CreateLoginDto());

            await act.Should().ThrowExactlyAsync<UnauthorizedException>();
            _tokenService.DidNotReceive().CreateToken(Arg.Any<ApplicationUser>());
        }

        [Fact]
        public async Task LoginAsync_returns_the_token_for_valid_credentials()
        {
            var user = new ApplicationUser { Id = "user-1", Email = "user@example.test" };
            _userManager.FindByEmailAsync("user@example.test").Returns(user);
            _signInManager.CheckPasswordSignInAsync(user, Password, false).Returns(SignInResult.Success);
            _tokenService.CreateToken(user).Returns("jwt");

            (await _service.LoginAsync(CreateLoginDto())).Should().Be("jwt");
        }
    }
}
