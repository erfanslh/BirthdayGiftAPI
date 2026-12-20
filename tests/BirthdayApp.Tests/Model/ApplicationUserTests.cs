using AwesomeAssertions;
using BirthdayApp.Model;

namespace BirthdayApp.Tests.Model
{
    public class ApplicationUserTests
    {
        [Theory]
        [InlineData("Ann", "Lee", "Ann Lee")]
        [InlineData("Ann", "", "Ann")]
        [InlineData("", "Lee", "Lee")]
        public void Full_name_joins_first_and_last_name(string firstName, string lastName, string expected)
        {
            new ApplicationUser { FirstName = firstName, LastName = lastName }.FullName.Should().Be(expected);
        }

        [Fact]
        public void Profile_is_complete_with_both_names_and_a_birthday()
        {
            new ApplicationUser { FirstName = "Ann", LastName = "Lee", BirthDate = new DateOnly(1990, 1, 1) }
                .ProfileComplete.Should().BeTrue();
        }

        [Theory]
        [InlineData("", "Lee", true)]
        [InlineData("Ann", "", true)]
        [InlineData("Ann", "Lee", false)]
        public void Profile_is_incomplete_without_a_name_or_a_birthday(string firstName, string lastName, bool hasBirthday)
        {
            new ApplicationUser
            {
                FirstName = firstName,
                LastName = lastName,
                BirthDate = hasBirthday ? new DateOnly(1990, 1, 1) : null
            }.ProfileComplete.Should().BeFalse();
        }
    }
}
