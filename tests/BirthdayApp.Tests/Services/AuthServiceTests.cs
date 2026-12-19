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
        private readonly IPasswordHasher<ApplicationUser> _passwordHasher = Substitute.For<IPasswordHasher<ApplicationUser>>();
        private readonly AuthService _service;

        public AuthServiceTests()
        {
            _signInManager = Substitute.For<SignInManager<ApplicationUser>>(
                _userManager, Substitute.For<IHttpContextAccessor>(),
                Substitute.For<IUserClaimsPrincipalFactory<ApplicationUser>>(), null, null, null, null);
            var mapper = new MapperConfiguration(cfg => cfg.AddProfile<AutoMapperProfile>(), NullLoggerFactory.Instance).CreateMapper();
            _service = new AuthService(_userManager, _signInManager, _passwordHasher, _tokenService, mapper);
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

        private async Task<IDictionary<string, string[]>> RegisterErrorsAsync(params IdentityError[] errors)
        {
            _userManager.CreateAsync(Arg.Any<ApplicationUser>(), Password).Returns(IdentityResult.Failed(errors));

            var act = () => _service.RegisterAsync(CreateRegisterDto());

            return (await act.Should().ThrowExactlyAsync<ValidationFailedException>()).Which.Errors;
        }

        private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };

        [Theory]
        [InlineData("DuplicateEmail")]
        [InlineData("DuplicateUserName")]
        public async Task RegisterAsync_treats_a_taken_email_like_a_success(string code)
        {
            _userManager.CreateAsync(Arg.Any<ApplicationUser>(), Password).Returns(
                IdentityResult.Failed(Error(code, "Taken.")));

            var act = () => _service.RegisterAsync(CreateRegisterDto());

            await act.Should().NotThrowAsync();
        }

        [Fact]
        public async Task RegisterAsync_never_reports_a_taken_email_next_to_other_errors()
        {
            var errors = await RegisterErrorsAsync(
                Error("DuplicateUserName", "User name taken."),
                Error("DuplicateEmail", "Email taken."),
                Error("InvalidEmail", "Bad."));

            errors.Keys.Should().Equal("Email");
            errors["Email"].Should().Equal("Bad.");
        }

        [Theory]
        [InlineData("InvalidUserName")]
        [InlineData("InvalidEmail")]
        public async Task RegisterAsync_reports_user_name_and_email_errors_under_Email(string code)
        {
            var errors = await RegisterErrorsAsync(Error(code, "Bad."));

            errors["Email"].Should().Equal("Bad.");
        }

        [Fact]
        public async Task RegisterAsync_groups_password_errors_under_Password()
        {
            var errors = await RegisterErrorsAsync(
                Error("PasswordTooShort", "Short."),
                Error("PasswordRequiresUpper", "Upper."));

            errors.Keys.Should().Equal("Password");
            errors["Password"].Should().Equal("Short.", "Upper.");
        }

        [Fact]
        public async Task RegisterAsync_keeps_the_code_for_errors_without_a_field()
        {
            var errors = await RegisterErrorsAsync(Error("ConcurrencyFailure", "Try again."));

            errors["ConcurrencyFailure"].Should().Equal("Try again.");
        }

        [Fact]
        public async Task LoginAsync_throws_401_for_an_unknown_email()
        {
            _userManager.FindByEmailAsync("user@example.test").Returns((ApplicationUser?)null);

            var act = () => _service.LoginAsync(CreateLoginDto());

            (await act.Should().ThrowExactlyAsync<UnauthorizedException>()).WithMessage(AuthService.InvalidCredentials);
            _tokenService.DidNotReceive().CreateToken(Arg.Any<ApplicationUser>());
            _passwordHasher.Received(1).VerifyHashedPassword(Arg.Any<ApplicationUser>(), Arg.Any<string>(), Password);
        }

        [Fact]
        public async Task LoginAsync_throws_401_for_a_wrong_password()
        {
            var user = new ApplicationUser { Id = "user-1", Email = "user@example.test" };
            _userManager.FindByEmailAsync("user@example.test").Returns(user);
            _signInManager.CheckPasswordSignInAsync(user, Password, true).Returns(SignInResult.Failed);

            var act = () => _service.LoginAsync(CreateLoginDto());

            (await act.Should().ThrowExactlyAsync<UnauthorizedException>()).WithMessage(AuthService.InvalidCredentials);
            _tokenService.DidNotReceive().CreateToken(Arg.Any<ApplicationUser>());
            // Identity already hashed the password, so no extra dummy check is needed.
            _passwordHasher.DidNotReceive().VerifyHashedPassword(Arg.Any<ApplicationUser>(), Arg.Any<string>(), Arg.Any<string>());
        }

        [Theory]
        [InlineData(true)]    // locked out
        [InlineData(false)]   // not allowed (e.g. email not confirmed, from B-EmailCode)
        public async Task LoginAsync_refused_before_the_password_check_gets_the_same_401_and_spends_the_same_time(bool lockedOut)
        {
            var user = new ApplicationUser { Id = "user-1", Email = "user@example.test" };
            _userManager.FindByEmailAsync("user@example.test").Returns(user);
            _signInManager.CheckPasswordSignInAsync(user, Password, true)
                .Returns(lockedOut ? SignInResult.LockedOut : SignInResult.NotAllowed);

            var act = () => _service.LoginAsync(CreateLoginDto());

            (await act.Should().ThrowExactlyAsync<UnauthorizedException>()).WithMessage(AuthService.InvalidCredentials);
            _passwordHasher.Received(1).VerifyHashedPassword(Arg.Any<ApplicationUser>(), Arg.Any<string>(), Password);
        }

        [Fact]
        public async Task LoginAsync_returns_the_token_for_valid_credentials()
        {
            var user = new ApplicationUser { Id = "user-1", Email = "user@example.test" };
            _userManager.FindByEmailAsync("user@example.test").Returns(user);
            _signInManager.CheckPasswordSignInAsync(user, Password, true).Returns(SignInResult.Success);
            _tokenService.CreateToken(user).Returns("jwt");

            (await _service.LoginAsync(CreateLoginDto())).Should().Be("jwt");
        }
    }
}
