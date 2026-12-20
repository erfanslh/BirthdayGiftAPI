using BirthdayApp.Model;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Runtime.CompilerServices;
using System.Security.Claims;

namespace BirthdayApp.Controllers
{
    [ApiController]
    [Route("api/friends")]
    [Authorize]
    public class FriendsController : ControllerBase
    {
        
        private readonly IFriendshipService _service;
        public FriendsController(IFriendshipService service)
        {
            _service = service;
        }


        [HttpPost("requests/{receiverId}")]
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
        public async Task<IActionResult> GetAllFriends()
        {
            var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (user is null)
            {
                return Unauthorized();
            }

            return Ok(await _service.GetFriendsAsync(user));
        }
        
        [HttpGet("requests")]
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
