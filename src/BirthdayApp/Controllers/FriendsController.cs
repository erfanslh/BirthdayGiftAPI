using BirthdayApp.DTO;
using BirthdayApp.Model;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;
using System.Runtime.CompilerServices;
using System.Security.Claims;

namespace BirthdayApp.Controllers
{
    [ApiController]
    [Route("api/friends")]
    [Authorize]
    // Every error below names its type; the framework's 401 has no body.
    [ProducesErrorResponseType(typeof(void))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public class FriendsController : ControllerBase
    {
        
        private readonly IFriendshipService _service;
        private readonly IBirthdayService _birthdayService;
        public FriendsController(IFriendshipService service, IBirthdayService birthdayService)
        {
            _service = service;
            _birthdayService = birthdayService;
        }


        [HttpPost("requests/{receiverId}")]
        [ProducesResponseType(typeof(FriendRequestDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> SendRequest(string receiverId)
        {
            var requesterID = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (requesterID == null)
            {
                return Unauthorized();
            }
            var result = await _service.SendRequestAsync(requesterID, receiverId);
            return Ok(result);
        }

        [HttpPost("requests/{id}/accept")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> AcceptRequest(int id)
        {
            var findUser = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (findUser == null)
            {
                return Unauthorized();
            }
            await _service.AcceptAsync(id, findUser);
            return NoContent();
        }

        [HttpPost("requests/{id}/reject")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> DeclineRequest(int id)
        {
            var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (user is null)
            {
                return Unauthorized();
            }
            await _service.DeclineAsync(id, user);
            return NoContent();
        }

        [HttpDelete("{friendId}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> Unfriend(string friendId)
        {
            var requesterId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (requesterId == null)
            {
                return Unauthorized();
            }
            await _service.UnfriendAsync(requesterId, friendId);
            return NoContent();
        }
        [HttpDelete("requests/{receiverId}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> UndoRequest(string receiverId)
        {
            var requesterId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (requesterId == null)
            {
                return Unauthorized();
            }
            await _service.UndoRequestAsync(requesterId, receiverId);
            return NoContent();
        }

        [HttpGet]
        [ProducesResponseType(typeof(IReadOnlyList<FriendDTO>), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        public async Task<IActionResult> GetAllFriends()
        {
            var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (user is null)
            {
                return Unauthorized();
            }

            return Ok(await _service.GetFriendsAsync(user));
        }

        // GET /api/friends/birthdays?days=30
        [HttpGet("birthdays")]
        [ProducesResponseType(typeof(IReadOnlyList<UpcomingBirthdayDTO>), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> GetUpcomingBirthdays([FromQuery] UpcomingBirthdaysQueryDTO query)
        {
            var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (user is null)
            {
                return Unauthorized();
            }

            return Ok(await _birthdayService.GetUpcomingAsync(user, query.Days));
        }
        
        [HttpGet("requests")]
        [ProducesResponseType(typeof(FriendRequestsDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        public async Task<IActionResult> GetPendingRequests()
        {
            var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (user is null)
            {
                return Unauthorized();
            }

            return Ok(await _service.GetPendingRequestsAsync(user));
        }
    }
}
