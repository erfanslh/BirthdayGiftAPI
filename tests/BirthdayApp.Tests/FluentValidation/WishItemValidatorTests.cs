using BirthdayApp.DTO;
using BirthdayApp.FluentValidation;
using FluentValidation;
using FluentValidation.TestHelper;

namespace BirthdayApp.Tests.FluentValidation
{
    /// <summary>
    /// Adding and updating a wish follow the same rules; every test here runs for both validators.
    /// </summary>
    public abstract class WishItemValidatorTests<TDto> where TDto : class
    {
        protected abstract IValidator<TDto> Validator { get; }

        protected abstract TDto Create(string title, string? description = null, string? link = null);

        private TestValidationResult<TDto> Validate(string title, string? description = null, string? link = null) =>
            ((AbstractValidator<TDto>)Validator).TestValidate(Create(title, description, link));

        [Fact]
        public void Valid_wish_has_no_errors()
        {
            Validate("Book", "A good one", "https://example.com/book").ShouldNotHaveAnyValidationErrors();
        }

        [Fact]
        public void Wish_without_description_and_link_is_valid()
        {
            Validate("Book").ShouldNotHaveAnyValidationErrors();
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Empty_title_has_error(string title)
        {
            Validate(title).ShouldHaveValidationErrorFor("Title");
        }

        [Fact]
        public void Title_with_100_characters_is_valid()
        {
            Validate(new string('a', 100)).ShouldNotHaveValidationErrorFor("Title");
        }

        [Fact]
        public void Title_longer_than_100_characters_has_error()
        {
            Validate(new string('a', 101)).ShouldHaveValidationErrorFor("Title");
        }

        [Fact]
        public void Description_with_1000_characters_is_valid()
        {
            Validate("Book", description: new string('a', 1000)).ShouldNotHaveValidationErrorFor("Description");
        }

        [Fact]
        public void Description_longer_than_1000_characters_has_error()
        {
            Validate("Book", description: new string('a', 1001)).ShouldHaveValidationErrorFor("Description");
        }

        [Theory]
        [InlineData("http://example.com")]
        [InlineData("https://example.com/item?id=1")]
        public void Http_and_https_links_are_valid(string link)
        {
            Validate("Book", link: link).ShouldNotHaveValidationErrorFor("Link");
        }

        [Theory]
        [InlineData("javascript:alert(1)")]
        [InlineData("JavaScript:alert(1)")]
        [InlineData("data:text/html,<script>alert(1)</script>")]
        [InlineData("ftp://example.com/file")]
        [InlineData("file:///etc/passwd")]
        [InlineData("/relative/path")]
        [InlineData("not a url")]
        public void Link_that_is_not_an_absolute_http_url_has_error(string link)
        {
            Validate("Book", link: link).ShouldHaveValidationErrorFor("Link");
        }

        [Fact]
        public void Link_longer_than_2048_characters_has_error()
        {
            var link = "https://example.com/" + new string('a', 2048);

            Validate("Book", link: link).ShouldHaveValidationErrorFor("Link");
        }
    }

    public class AddWishItemValidatorTests : WishItemValidatorTests<AddWishItemDTO>
    {
        protected override IValidator<AddWishItemDTO> Validator { get; } = new AddWishItemValidator();

        protected override AddWishItemDTO Create(string title, string? description = null, string? link = null) =>
            new() { Title = title, Description = description, Link = link };
    }

    public class UpdateWishItemValidatorTests : WishItemValidatorTests<UpdateWishItemDTO>
    {
        protected override IValidator<UpdateWishItemDTO> Validator { get; } = new UpdateWishItemValidator();

        protected override UpdateWishItemDTO Create(string title, string? description = null, string? link = null) =>
            new() { Title = title, Description = description, Link = link };
    }
}
