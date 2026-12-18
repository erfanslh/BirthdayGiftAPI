using BirthdayApp.Model;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Runtime.CompilerServices;
using System.Security.Claims;

namespace BirthdayApp.Controller
{
    [ApiController]
    [Route("api/friends")]
    [Authorize]
    public class FriendshipController : ControllerBase
    {
        
        private readonly IFriendshipService _service;
        public FriendshipController(IFriendshipService service)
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
            var getFriendshipID = await _service.GetFriendshipByIdAsync(id);
            if (getFriendshipID.RequesterId == findUser)
            {
                return Problem(detail: "Request has to be answered by the receiver", statusCode: StatusCodes.Status400BadRequest);
            }

            var success = await _service.AcceptAsync(id);
            
            if (!success)
            {
                return Problem(detail: "The request cannot be accepted", statusCode: StatusCodes.Status400BadRequest);
            }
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
            var friendshipIp = await _service.GetFriendshipByIdAsync(id);
            if (user == friendshipIp.RequesterId )
            {
                return Problem(detail: "Request has to be answered by the receiver", statusCode: StatusCodes.Status400BadRequest);
            }
            var reject = await _service.DeclineAsync(id);
            if (!reject)
            {
                return Problem(detail: "The request cannot be declined", statusCode: StatusCodes.Status400BadRequest);
            }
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
            var finalFriendship = await _service.AcceptedFriendsAsync(requesterId, friendId);
            if (finalFriendship.RequesterId != requesterId)
            {
                return Unauthorized();
            }
            var final = await _service.Unfriend(requesterId, friendId);
            return Ok(final);
        }
        [HttpDelete("requests/{receiverId}")]
        public async Task<IActionResult> UndoRequest(string receiverId)
        {
            var requesterId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (requesterId == null)
            {
                return Unauthorized();
            }
            var getFriendshipID = await _service.PendingFriendRequestsAsync(requesterId, receiverId);
            if (getFriendshipID.RequesterId != requesterId)
            {
                return Unauthorized();
            }
            var resutlt = await _service.UndoRequestAsync(requesterId,receiverId);
            return Ok(resutlt);
        }

        [HttpGet]
        public async Task<IActionResult> GetAllFriends()
        {
            var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (user is null)
            {
                return Unauthorized();
            }

            var friendList = await _service.GetFriendAsync(user);
            return Ok(friendList);
        }
        
        [HttpGet("requests")]
        public async Task<IActionResult> GetPendingRequests()
        {
            var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (user is null)
            {
                return Unauthorized();
            }

            var getPendings = await _service.GetPendingResultAsync(user);
            return Ok(getPendings);
        }
    }
}
