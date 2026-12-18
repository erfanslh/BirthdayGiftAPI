using AutoMapper;
using AwesomeAssertions;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Identity;
using NSubstitute;

namespace BirthdayApp.Tests.Services
{
    public class FriendshipServiceTests
    {
        private const string RequesterId = "requester";
        private const string ReceiverId = "receiver";

        private readonly IFriendshipRepository _repository = Substitute.For<IFriendshipRepository>();
        private readonly IMapper _mapper = Substitute.For<IMapper>();
        private readonly FriendshipService _service;

        public FriendshipServiceTests()
        {
            var userManager = Substitute.For<UserManager<ApplicationUser>>(
                Substitute.For<IUserStore<ApplicationUser>>(),
                null, null, null, null, null, null, null, null);
            _service = new FriendshipService(_repository, _mapper, userManager);
        }

        private static Friendship CreateFriendship(FriendshipStatus status) => new()
        {
            Id = 1,
            RequesterId = RequesterId,
            ReceiverId = ReceiverId,
            Status = status
        };

        [Fact]
        public async Task AcceptAsync_throws_when_friendship_not_found()
        {
            _repository.GetByIdAsync(1).Returns((Friendship?)null);

            var act = () => _service.AcceptAsync(1);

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

            var act = () => _service.AcceptAsync(1);

            await act.Should().ThrowExactlyAsync<ConflictException>();
            friendship.Status.Should().Be(status);
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task AcceptAsync_marks_pending_request_as_accepted_and_saves()
        {
            var friendship = CreateFriendship(FriendshipStatus.Pending);
            _repository.GetByIdAsync(1).Returns(friendship);

            var result = await _service.AcceptAsync(1);

            result.Should().BeTrue();
            friendship.Status.Should().Be(FriendshipStatus.Accepted);
            await _repository.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task DeclineAsync_throws_when_friendship_not_found()
        {
            _repository.GetByIdAsync(1).Returns((Friendship?)null);

            var act = () => _service.DeclineAsync(1);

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

            var act = () => _service.DeclineAsync(1);

            await act.Should().ThrowExactlyAsync<ConflictException>();
            friendship.Status.Should().Be(status);
            await _repository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task DeclineAsync_marks_pending_request_as_rejected_and_saves()
        {
            var friendship = CreateFriendship(FriendshipStatus.Pending);
            _repository.GetByIdAsync(1).Returns(friendship);

            var result = await _service.DeclineAsync(1);

            result.Should().BeTrue();
            friendship.Status.Should().Be(FriendshipStatus.Rejected);
            await _repository.Received(1).SaveChangesAsync();
        }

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
        public async Task Unfriend_throws_when_no_accepted_friendship_exists()
        {
            _repository.AcceptedFriendshipAsync(RequesterId, ReceiverId).Returns((Friendship?)null);

            var act = () => _service.Unfriend(RequesterId, ReceiverId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _repository.DidNotReceive().Remove(Arg.Any<int>());
        }

        [Fact]
        public async Task Unfriend_removes_accepted_friendship()
        {
            _repository.AcceptedFriendshipAsync(RequesterId, ReceiverId).Returns(CreateFriendship(FriendshipStatus.Accepted));

            await _service.Unfriend(RequesterId, ReceiverId);

            await _repository.Received(1).Remove(1);
        }

        [Fact]
        public async Task Unfriend_saves_exactly_once()
        {
            _repository.AcceptedFriendshipAsync(RequesterId, ReceiverId).Returns(CreateFriendship(FriendshipStatus.Accepted));

            await _service.Unfriend(RequesterId, ReceiverId);

            await _repository.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task UndoRequestAsync_loads_the_request_only_once()
        {
            _repository.GetFriendshipAsync(RequesterId, ReceiverId).Returns(CreateFriendship(FriendshipStatus.Pending));

            await _service.UndoRequestAsync(RequesterId, ReceiverId);

            await _repository.Received(1).GetFriendshipAsync(RequesterId, ReceiverId);
        }

        [Fact]
        public async Task SendRequestAsync_adds_pending_request_and_saves_exactly_once()
        {
            await _service.SendRequestAsync(RequesterId, ReceiverId);

            await _repository.Received(1).AddAsync(Arg.Is<Friendship>(f =>
                f.RequesterId == RequesterId &&
                f.ReceiverId == ReceiverId &&
                f.Status == FriendshipStatus.Pending));
            await _repository.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task GetFriendshipByIdAsync_throws_when_friendship_not_found()
        {
            _repository.GetByIdAsync(1).Returns((Friendship?)null);

            var act = () => _service.GetFriendshipByIdAsync(1);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
        }
    }
}
