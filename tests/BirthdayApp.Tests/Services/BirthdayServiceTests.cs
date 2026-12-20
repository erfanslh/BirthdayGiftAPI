using AutoMapper;
using AwesomeAssertions;
using BirthdayApp.AutoMapper;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using BirthdayApp.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BirthdayApp.Tests.Services
{
    public class BirthdayServiceTests
    {
        private const string Me = "me";

        private readonly IFriendshipRepository _friendships = Substitute.For<IFriendshipRepository>();
        private readonly IMapper _mapper =
            new MapperConfiguration(cfg => cfg.AddProfile<AutoMapperProfile>(), NullLoggerFactory.Instance).CreateMapper();

        private BirthdayService ServiceOn(DateOnly today) =>
            ServiceAt(new DateTimeOffset(today.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero));

        private BirthdayService ServiceAt(DateTimeOffset now) =>
            new(_friendships, _mapper, new FixedTimeProvider(now));

        private void FriendsAre(params ApplicationUser[] friends) =>
            _friendships.GetFriendsOfUserAsync(Me).Returns(friends);

        private static ApplicationUser Friend(string id, DateOnly? birthDate, string firstName = "Bob", string lastName = "Stone") =>
            new() { Id = id, FirstName = firstName, LastName = lastName, BirthDate = birthDate };

        [Fact]
        public async Task A_birthday_later_this_year_is_listed_with_its_date_days_and_age()
        {
            FriendsAre(Friend("bob", new DateOnly(1990, 6, 11), "Bob", "Stone"));

            var result = (await ServiceOn(new DateOnly(2026, 6, 1)).GetUpcomingAsync(Me, 30)).Single();

            result.UserId.Should().Be("bob");
            result.FirstName.Should().Be("Bob");
            result.LastName.Should().Be("Stone");
            result.BirthDate.Should().Be(new DateOnly(1990, 6, 11));
            result.NextBirthday.Should().Be(new DateOnly(2026, 6, 11));
            result.DaysUntil.Should().Be(10);
            result.TurningAge.Should().Be(36);
        }

        [Fact]
        public async Task A_birthday_today_counts_as_zero_days()
        {
            FriendsAre(Friend("bob", new DateOnly(1990, 6, 1)));

            var result = (await ServiceOn(new DateOnly(2026, 6, 1)).GetUpcomingAsync(Me, 30)).Single();

            result.NextBirthday.Should().Be(new DateOnly(2026, 6, 1));
            result.DaysUntil.Should().Be(0);
            result.TurningAge.Should().Be(36);
        }

        [Fact]
        public async Task A_birthday_that_already_passed_this_year_moves_to_next_year()
        {
            FriendsAre(Friend("bob", new DateOnly(1990, 5, 31)));

            var result = (await ServiceOn(new DateOnly(2026, 6, 1)).GetUpcomingAsync(Me, 365)).Single();

            result.NextBirthday.Should().Be(new DateOnly(2027, 5, 31));
            result.DaysUntil.Should().Be(364);
            result.TurningAge.Should().Be(37);
        }

        [Fact]
        public async Task A_january_birthday_is_found_in_december_across_the_year_end()
        {
            FriendsAre(Friend("bob", new DateOnly(1996, 1, 3)));

            var result = (await ServiceOn(new DateOnly(2026, 12, 20)).GetUpcomingAsync(Me, 30)).Single();

            result.NextBirthday.Should().Be(new DateOnly(2027, 1, 3));
            result.DaysUntil.Should().Be(14);
            result.TurningAge.Should().Be(31);
        }

        [Fact]
        public async Task A_29_february_birthday_is_on_28_february_in_a_non_leap_year()
        {
            FriendsAre(Friend("bob", new DateOnly(2000, 2, 29)));

            var result = (await ServiceOn(new DateOnly(2027, 2, 20)).GetUpcomingAsync(Me, 30)).Single();

            result.NextBirthday.Should().Be(new DateOnly(2027, 2, 28));
            result.DaysUntil.Should().Be(8);
            result.TurningAge.Should().Be(27);
        }

        [Fact]
        public async Task A_29_february_birthday_is_on_29_february_in_a_leap_year()
        {
            FriendsAre(Friend("bob", new DateOnly(2000, 2, 29)));

            var result = (await ServiceOn(new DateOnly(2028, 2, 20)).GetUpcomingAsync(Me, 30)).Single();

            result.NextBirthday.Should().Be(new DateOnly(2028, 2, 29));
            result.DaysUntil.Should().Be(9);
            result.TurningAge.Should().Be(28);
        }

        [Fact]
        public async Task A_29_february_birthday_is_today_on_28_february_of_a_non_leap_year()
        {
            FriendsAre(Friend("bob", new DateOnly(2000, 2, 29)));

            var result = (await ServiceOn(new DateOnly(2027, 2, 28)).GetUpcomingAsync(Me, 30)).Single();

            result.DaysUntil.Should().Be(0);
        }

        [Fact]
        public async Task The_window_includes_the_last_day_and_nothing_after_it()
        {
            FriendsAre(
                Friend("in", new DateOnly(1990, 6, 11)),
                Friend("out", new DateOnly(1990, 6, 12)));

            var result = await ServiceOn(new DateOnly(2026, 6, 1)).GetUpcomingAsync(Me, 10);

            result.Select(r => r.UserId).Should().Equal("in");
        }

        [Fact]
        public async Task Friends_without_a_birthday_are_left_out()
        {
            FriendsAre(Friend("bob", null));

            (await ServiceOn(new DateOnly(2026, 6, 1)).GetUpcomingAsync(Me, 365)).Should().BeEmpty();
        }

        [Fact]
        public async Task Results_are_sorted_by_days_until_then_first_name_then_last_name()
        {
            FriendsAre(
                Friend("later", new DateOnly(1990, 6, 20), "Al", "Able"),
                Friend("bob-zed", new DateOnly(1990, 6, 5), "Bob", "Zed"),
                Friend("bob-adams", new DateOnly(1985, 6, 5), "Bob", "Adams"),
                Friend("ann", new DateOnly(1992, 6, 5), "Ann", "Young"));

            var result = await ServiceOn(new DateOnly(2026, 6, 1)).GetUpcomingAsync(Me, 30);

            result.Select(r => r.UserId).Should().Equal("ann", "bob-adams", "bob-zed", "later");
        }

        [Fact]
        public async Task Today_is_the_utc_date()
        {
            // 23:30 in New York on 20 December is already 21 December in UTC.
            FriendsAre(Friend("bob", new DateOnly(1990, 12, 21)));
            var service = ServiceAt(new DateTimeOffset(2026, 12, 20, 23, 30, 0, TimeSpan.FromHours(-5)));

            var result = (await service.GetUpcomingAsync(Me, 30)).Single();

            result.DaysUntil.Should().Be(0);
        }
    }
}
