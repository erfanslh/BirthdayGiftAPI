using AutoMapper;
using AwesomeAssertions;
using BirthdayApp.AutoMapper;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BirthdayApp.Tests.Services
{
    public class FriendshipServiceTests
    {
        private const string RequesterId = "requester";
        private const string ReceiverId = "receiver";

        private readonly IFriendshipRepository _repository = Substitute.For<IFriendshipRepository>();
        private readonly IWishItemRepository _wishRepository = Substitute.For<IWishItemRepository>();
        private readonly IDbContextTransaction _transaction = Substitute.For<IDbContextTransaction>();
        private readonly IMapper _mapper = Substitute.For<IMapper>();
        private readonly UserManager<ApplicationUser> _userManager = Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(),
            null, null, null, null, null, null, null, null);
        private readonly FriendshipService _service;

        public FriendshipServiceTests()
        {
            _service = new FriendshipService(_repository, _wishRepository, _mapper, _userManager);
            _repository.BeginTransactionAsync().Returns(_transaction);
        }

        private void ReceiverExists() =>
            _userManager.FindByIdAsync(ReceiverId).Returns(new ApplicationUser { Id = ReceiverId, FirstName = "Receiver" });

        private static Friendship CreateFriendship(FriendshipStatus status) => new()
        {
            Id = 1,
            RequesterId = RequesterId,
            ReceiverId = ReceiverId,
            Status = status
        };

        private const string ThirdUserId = "third-user";

        #region Accept

        [Fact]
        public async Task AcceptAsync_throws_when_friendship_not_found()
        {
            _repository.GetByIdAsync(1).Returns((Friendship?)null);

            var act = () => _service.AcceptAsync(1, ReceiverId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
        }

        [Theory]
        [InlineData(FriendshipStatus.Accepted)]
        [InlineData(FriendshipStatus.Rejected)]
        [InlineData(FriendshipStatus.Blocked)]
        public async Task AcceptAsync_throws_when_request_is_not_pending(FriendshipStatus status)
        {
            var friendship = CreateFriendship(status);
            _repository.GetByIdAsync(1).Returns(friendship);

            var act = () => _service.AcceptAsync(1, ReceiverId);

            await act.Should().ThrowExactlyAsync<ConflictException>();
            friendship.Status.Should().Be(status);
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task AcceptAsync_receiver_accepts_pending_request_and_saves_once()
        {
            var friendship = CreateFriendship(FriendshipStatus.Pending);
            _repository.GetByIdAsync(1).Returns(friendship);

            await _service.AcceptAsync(1, ReceiverId);

            friendship.Status.Should().Be(FriendshipStatus.Accepted);
            await _repository.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task AcceptAsync_requester_is_forbidden()
        {
            var friendship = CreateFriendship(FriendshipStatus.Pending);
            _repository.GetByIdAsync(1).Returns(friendship);

            var act = () => _service.AcceptAsync(1, RequesterId);

            await act.Should().ThrowExactlyAsync<ForbiddenException>();
            friendship.Status.Should().Be(FriendshipStatus.Pending);
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task AcceptAsync_third_user_gets_not_found()
        {
            var friendship = CreateFriendship(FriendshipStatus.Pending);
            _repository.GetByIdAsync(1).Returns(friendship);

            var act = () => _service.AcceptAsync(1, ThirdUserId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            friendship.Status.Should().Be(FriendshipStatus.Pending);
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task AcceptAsync_third_user_gets_not_found_even_when_request_is_already_answered()
        {
            _repository.GetByIdAsync(1).Returns(CreateFriendship(FriendshipStatus.Accepted));

            var act = () => _service.AcceptAsync(1, ThirdUserId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
        }

        #endregion

        #region Decline

        [Fact]
        public async Task DeclineAsync_throws_when_friendship_not_found()
        {
            _repository.GetByIdAsync(1).Returns((Friendship?)null);

            var act = () => _service.DeclineAsync(1, ReceiverId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
        }

        [Theory]
        [InlineData(FriendshipStatus.Accepted)]
        [InlineData(FriendshipStatus.Rejected)]
        [InlineData(FriendshipStatus.Blocked)]
        public async Task DeclineAsync_throws_when_request_is_not_pending(FriendshipStatus status)
        {
            var friendship = CreateFriendship(status);
            _repository.GetByIdAsync(1).Returns(friendship);

            var act = () => _service.DeclineAsync(1, ReceiverId);

            await act.Should().ThrowExactlyAsync<ConflictException>();
            friendship.Status.Should().Be(status);
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task DeclineAsync_receiver_rejects_pending_request_and_saves_once()
        {
            var friendship = CreateFriendship(FriendshipStatus.Pending);
            _repository.GetByIdAsync(1).Returns(friendship);

            await _service.DeclineAsync(1, ReceiverId);

            friendship.Status.Should().Be(FriendshipStatus.Rejected);
            await _repository.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task DeclineAsync_requester_is_forbidden()
        {
            var friendship = CreateFriendship(FriendshipStatus.Pending);
            _repository.GetByIdAsync(1).Returns(friendship);

            var act = () => _service.DeclineAsync(1, RequesterId);

            await act.Should().ThrowExactlyAsync<ForbiddenException>();
            friendship.Status.Should().Be(FriendshipStatus.Pending);
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task DeclineAsync_third_user_gets_not_found()
        {
            var friendship = CreateFriendship(FriendshipStatus.Pending);
            _repository.GetByIdAsync(1).Returns(friendship);

            var act = () => _service.DeclineAsync(1, ThirdUserId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            friendship.Status.Should().Be(FriendshipStatus.Pending);
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        #endregion

        [Fact]
        public async Task UndoRequestAsync_throws_when_no_request_exists()
        {
            _repository.GetFriendshipAsync(RequesterId, ReceiverId).Returns((Friendship?)null);

            var act = () => _service.UndoRequestAsync(RequesterId, ReceiverId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _repository.DidNotReceive().Remove(Arg.Any<int>());
        }

        [Theory]
        [InlineData(FriendshipStatus.Accepted)]
        [InlineData(FriendshipStatus.Rejected)]
        [InlineData(FriendshipStatus.Blocked)]
        public async Task UndoRequestAsync_throws_when_request_is_not_pending(FriendshipStatus status)
        {
            _repository.GetFriendshipAsync(RequesterId, ReceiverId).Returns(CreateFriendship(status));

            var act = () => _service.UndoRequestAsync(RequesterId, ReceiverId);

            await act.Should().ThrowExactlyAsync<ConflictException>();
            await _repository.DidNotReceive().Remove(Arg.Any<int>());
        }

        [Fact]
        public async Task UndoRequestAsync_removes_pending_request()
        {
            _repository.GetFriendshipAsync(RequesterId, ReceiverId).Returns(CreateFriendship(FriendshipStatus.Pending));

            await _service.UndoRequestAsync(RequesterId, ReceiverId);

            await _repository.Received(1).Remove(1);
            await _repository.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task UnfriendAsync_throws_when_no_accepted_friendship_exists()
        {
            _repository.AcceptedFriendshipAsync(RequesterId, ReceiverId).Returns((Friendship?)null);

            var act = () => _service.UnfriendAsync(RequesterId, ReceiverId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _repository.DidNotReceive().Remove(Arg.Any<int>());
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task UnfriendAsync_releases_bookings_between_the_two_users_and_commits()
        {
            _repository.AcceptedFriendshipAsync(RequesterId, ReceiverId).Returns(CreateFriendship(FriendshipStatus.Accepted));

            await _service.UnfriendAsync(RequesterId, ReceiverId);

            Received.InOrder(() =>
            {
                _repository.BeginTransactionAsync();
                _repository.Remove(1);
                _repository.SaveChangesAsync();
                _wishRepository.ReleaseBookingsBetweenAsync(RequesterId, ReceiverId);
                _transaction.CommitAsync(Arg.Any<CancellationToken>());
            });
        }

        [Fact]
        public async Task UnfriendAsync_does_not_commit_when_releasing_bookings_fails()
        {
            _repository.AcceptedFriendshipAsync(RequesterId, ReceiverId).Returns(CreateFriendship(FriendshipStatus.Accepted));
            _wishRepository.ReleaseBookingsBetweenAsync(RequesterId, ReceiverId).Returns(Task.FromException(new InvalidOperationException()));

            var act = () => _service.UnfriendAsync(RequesterId, ReceiverId);

            await act.Should().ThrowExactlyAsync<InvalidOperationException>();
            await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
            await _transaction.Received(1).DisposeAsync();
        }

        [Fact]
        public async Task UnfriendAsync_releases_nothing_when_not_friends()
        {
            _repository.AcceptedFriendshipAsync(RequesterId, ReceiverId).Returns((Friendship?)null);

            var act = () => _service.UnfriendAsync(RequesterId, ReceiverId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _wishRepository.DidNotReceive().ReleaseBookingsBetweenAsync(Arg.Any<string>(), Arg.Any<string>());
            await _repository.DidNotReceive().BeginTransactionAsync();
        }

        [Fact]
        public async Task UnfriendAsync_removes_accepted_friendship()
        {
            _repository.AcceptedFriendshipAsync(RequesterId, ReceiverId).Returns(CreateFriendship(FriendshipStatus.Accepted));

            await _service.UnfriendAsync(RequesterId, ReceiverId);

            await _repository.Received(1).Remove(1);
        }

        [Fact]
        public async Task UnfriendAsync_by_the_original_receiver_removes_the_friendship()
        {
            _repository.AcceptedFriendshipAsync(ReceiverId, RequesterId).Returns(CreateFriendship(FriendshipStatus.Accepted));

            await _service.UnfriendAsync(ReceiverId, RequesterId);

            await _repository.Received(1).Remove(1);
            await _repository.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task UnfriendAsync_saves_exactly_once()
        {
            _repository.AcceptedFriendshipAsync(RequesterId, ReceiverId).Returns(CreateFriendship(FriendshipStatus.Accepted));

            await _service.UnfriendAsync(RequesterId, ReceiverId);

            await _repository.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task UndoRequestAsync_loads_the_request_only_once()
        {
            _repository.GetFriendshipAsync(RequesterId, ReceiverId).Returns(CreateFriendship(FriendshipStatus.Pending));

            await _service.UndoRequestAsync(RequesterId, ReceiverId);

            await _repository.Received(1).GetFriendshipAsync(RequesterId, ReceiverId);
        }

        #region SendRequest

        [Fact]
        public async Task SendRequestAsync_adds_pending_request_and_saves_exactly_once()
        {
            ReceiverExists();

            await _service.SendRequestAsync(RequesterId, ReceiverId);

            await _repository.Received(1).AddAsync(Arg.Is<Friendship>(f =>
                f.RequesterId == RequesterId &&
                f.ReceiverId == ReceiverId &&
                f.Status == FriendshipStatus.Pending));
            await _repository.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task SendRequestAsync_to_yourself_is_refused()
        {
            _userManager.FindByIdAsync(RequesterId).Returns(new ApplicationUser { Id = RequesterId, FirstName = "Me" });

            var act = () => _service.SendRequestAsync(RequesterId, RequesterId);

            await act.Should().ThrowExactlyAsync<BadRequestException>();
            await _repository.DidNotReceive().AddAsync(Arg.Any<Friendship>());
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task SendRequestAsync_to_unknown_user_is_not_found()
        {
            _userManager.FindByIdAsync(ReceiverId).Returns((ApplicationUser?)null);

            var act = () => _service.SendRequestAsync(RequesterId, ReceiverId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _repository.DidNotReceive().AddAsync(Arg.Any<Friendship>());
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task SendRequestAsync_with_an_active_relationship_is_a_conflict()
        {
            ReceiverExists();
            _repository.ExistsActiveBetweenAsync(RequesterId, ReceiverId).Returns(true);

            var act = () => _service.SendRequestAsync(RequesterId, ReceiverId);

            await act.Should().ThrowExactlyAsync<ConflictException>();
            await _repository.DidNotReceive().AddAsync(Arg.Any<Friendship>());
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        #endregion

        #region Lists (real mapper)

        private FriendshipService ServiceWithRealMapper() => new(_repository, _wishRepository,
            new MapperConfiguration(cfg => cfg.AddProfile<AutoMapperProfile>(), NullLoggerFactory.Instance).CreateMapper(),
            _userManager);

        private static ApplicationUser User(string id) => new() { Id = id, FirstName = id, LastName = "Last" };

        [Fact]
        public async Task GetFriendsAsync_returns_the_friends_as_users()
        {
            _repository.GetFriendsOfUserAsync(RequesterId).Returns([User("ann"), User("bob")]);

            var friends = await ServiceWithRealMapper().GetFriendsAsync(RequesterId);

            friends.Select(f => f.Id).Should().Equal("ann", "bob");
        }

        [Fact]
        public async Task GetPendingRequestsAsync_splits_incoming_and_outgoing_and_shows_the_other_user()
        {
            var me = User("me");
            var ann = User("ann");
            var bob = User("bob");
            _repository.GetPendingRequestsAsync("me").Returns(
            [
                new Friendship { Id = 1, RequesterId = ann.Id, Requester = ann, ReceiverId = me.Id, Receiver = me },
                new Friendship { Id = 2, RequesterId = me.Id, Requester = me, ReceiverId = bob.Id, Receiver = bob },
            ]);

            var requests = await ServiceWithRealMapper().GetPendingRequestsAsync("me");

            requests.Incoming.Select(r => (r.RequestId, r.UserId)).Should().Equal((1, "ann"));
            requests.Outgoing.Select(r => (r.RequestId, r.UserId)).Should().Equal((2, "bob"));
        }

        [Fact]
        public async Task SendRequestAsync_returns_the_receiver_as_the_other_user()
        {
            _userManager.FindByIdAsync(ReceiverId).Returns(new ApplicationUser { Id = ReceiverId, FirstName = "Ann", LastName = "Lee" });

            var sent = await ServiceWithRealMapper().SendRequestAsync(RequesterId, ReceiverId);

            sent.UserId.Should().Be(ReceiverId);
            sent.FirstName.Should().Be("Ann");
            sent.LastName.Should().Be("Lee");
        }

        #endregion
    }
}
