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
        private readonly IVerificationCodeService _codes = Substitute.For<IVerificationCodeService>();
        private readonly AuthService _service;

        public AuthServiceTests()
        {
            _signInManager = Substitute.For<SignInManager<ApplicationUser>>(
                _userManager, Substitute.For<IHttpContextAccessor>(),
                Substitute.For<IUserClaimsPrincipalFactory<ApplicationUser>>(), null, null, null, null);
            var mapper = new MapperConfiguration(cfg => cfg.AddProfile<AutoMapperProfile>(), NullLoggerFactory.Instance).CreateMapper();
            _service = new AuthService(_userManager, _signInManager, _passwordHasher, _tokenService, _codes,
                Substitute.For<IGoogleTokenValidator>(), mapper);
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
        public async Task RegisterAsync_emails_a_code_to_the_new_user()
        {
            _userManager.CreateAsync(Arg.Any<ApplicationUser>(), Password).Returns(IdentityResult.Success);

            await _service.RegisterAsync(CreateRegisterDto());

            await _codes.Received(1).SendCodeAsync(Arg.Is<ApplicationUser>(u => u.Email == "new@example.test"));
        }

        private ApplicationUser TakenEmail(bool confirmed)
        {
            var existing = new ApplicationUser { Id = "existing", Email = "new@example.test", EmailConfirmed = confirmed };
            _userManager.CreateAsync(Arg.Any<ApplicationUser>(), Password)
                .Returns(IdentityResult.Failed(Error("DuplicateEmail", "Taken.")));
            _userManager.FindByEmailAsync("new@example.test").Returns(existing);
            _userManager.RemovePasswordAsync(existing).Returns(IdentityResult.Success);
            _userManager.AddPasswordAsync(existing, Password).Returns(IdentityResult.Success);
            return existing;
        }

        [Fact]
        public async Task RegisterAsync_with_a_taken_confirmed_email_tells_the_owner_and_changes_nothing()
        {
            var existing = TakenEmail(confirmed: true);

            await _service.RegisterAsync(CreateRegisterDto());

            await _codes.Received(1).SendAccountExistsAsync(existing);
            await _codes.DidNotReceive().SendCodeAsync(Arg.Any<ApplicationUser>());
            await _userManager.DidNotReceive().RemovePasswordAsync(Arg.Any<ApplicationUser>());
        }

        [Fact]
        public async Task RegisterAsync_with_a_taken_unconfirmed_email_takes_the_newest_password_and_sends_a_code()
        {
            var existing = TakenEmail(confirmed: false);

            await _service.RegisterAsync(CreateRegisterDto());

            Received.InOrder(() =>
            {
                _userManager.RemovePasswordAsync(existing);
                _userManager.AddPasswordAsync(existing, Password);
                _codes.SendCodeAsync(existing);
            });
            await _codes.DidNotReceive().SendAccountExistsAsync(Arg.Any<ApplicationUser>());
        }

        private const string Code = "123456";

        private static VerifyEmailDTO VerifyDto() => new() { Email = "user@example.test", Password = Password, Code = Code };

        private async Task ShouldRefuseVerifyAsync()
        {
            var act = () => _service.VerifyEmailAsync(VerifyDto());

            (await act.Should().ThrowExactlyAsync<BadRequestException>()).WithMessage(AuthService.InvalidCode);
            _tokenService.DidNotReceive().CreateToken(Arg.Any<ApplicationUser>());
            await _userManager.DidNotReceive().UpdateAsync(Arg.Any<ApplicationUser>());
        }

        // Every refusal costs two hash checks (password + code), like a real attempt.
        private void ShouldSpendDummyChecksFor(params string[] values)
        {
            foreach (var value in values)
            {
                _passwordHasher.Received(1).VerifyHashedPassword(Arg.Any<ApplicationUser>(), Arg.Any<string>(), value);
            }
        }

        private ApplicationUser UnconfirmedUser(bool rightPassword = true)
        {
            var user = new ApplicationUser { Id = "u" };
            _userManager.FindByEmailAsync("user@example.test").Returns(user);
            _userManager.CheckPasswordAsync(user, Password).Returns(rightPassword);
            return user;
        }

        [Fact]
        public async Task VerifyEmailAsync_refuses_an_unknown_email_and_spends_the_same_time()
        {
            _userManager.FindByEmailAsync("user@example.test").Returns((ApplicationUser?)null);

            await ShouldRefuseVerifyAsync();
            ShouldSpendDummyChecksFor(Password, Code);
        }

        [Fact]
        public async Task VerifyEmailAsync_refuses_an_already_confirmed_user_and_spends_the_same_time()
        {
            _userManager.FindByEmailAsync("user@example.test").Returns(new ApplicationUser { Id = "u", EmailConfirmed = true });

            await ShouldRefuseVerifyAsync();
            await _codes.DidNotReceive().VerifyAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
            ShouldSpendDummyChecksFor(Password, Code);
        }

        [Fact]
        public async Task VerifyEmailAsync_refuses_a_locked_out_user_without_checking_anything()
        {
            var user = UnconfirmedUser();
            _userManager.IsLockedOutAsync(user).Returns(true);

            await ShouldRefuseVerifyAsync();
            await _userManager.DidNotReceive().CheckPasswordAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
            await _codes.DidNotReceive().VerifyAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
            ShouldSpendDummyChecksFor(Password, Code);
        }

        [Fact]
        public async Task VerifyEmailAsync_refuses_a_wrong_password_without_using_up_a_code_try_and_counts_a_failure()
        {
            var user = UnconfirmedUser(rightPassword: false);

            await ShouldRefuseVerifyAsync();
            await _codes.DidNotReceive().VerifyAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
            await _userManager.Received(1).AccessFailedAsync(user);
            ShouldSpendDummyChecksFor(Code);
        }

        [Fact]
        public async Task VerifyEmailAsync_refuses_a_code_the_code_service_rejects_and_counts_a_failure()
        {
            var user = UnconfirmedUser();
            _codes.VerifyAsync(user, Code).Returns(false);

            await ShouldRefuseVerifyAsync();
            await _userManager.Received(1).AccessFailedAsync(user);
        }

        [Fact]
        public async Task VerifyEmailAsync_confirms_the_email_resets_failures_and_returns_a_token()
        {
            var user = UnconfirmedUser();
            _codes.VerifyAsync(user, Code).Returns(true);
            _userManager.UpdateAsync(user).Returns(IdentityResult.Success);
            _tokenService.CreateToken(user).Returns("jwt");

            (await _service.VerifyEmailAsync(VerifyDto())).Should().Be("jwt");
            await _userManager.Received(1).UpdateAsync(Arg.Is<ApplicationUser>(u => u.EmailConfirmed));
            await _userManager.Received(1).ResetAccessFailedCountAsync(user);
            await _userManager.DidNotReceive().AccessFailedAsync(Arg.Any<ApplicationUser>());
        }

        [Theory]
        [InlineData(false)]   // unknown email
        [InlineData(true)]    // already confirmed
        public async Task ResendCodeAsync_sends_nothing_for_an_unknown_or_confirmed_email(bool exists)
        {
            _userManager.FindByEmailAsync("user@example.test")
                .Returns(exists ? new ApplicationUser { EmailConfirmed = true } : null);

            await _service.ResendCodeAsync(new ResendCodeDTO { Email = "user@example.test" });

            await _codes.DidNotReceive().SendCodeAsync(Arg.Any<ApplicationUser>());
        }

        [Fact]
        public async Task ResendCodeAsync_sends_a_code_to_an_unconfirmed_user()
        {
            var user = new ApplicationUser { Id = "u" };
            _userManager.FindByEmailAsync("user@example.test").Returns(user);

            await _service.ResendCodeAsync(new ResendCodeDTO { Email = "user@example.test" });

            await _codes.Received(1).SendCodeAsync(user);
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
