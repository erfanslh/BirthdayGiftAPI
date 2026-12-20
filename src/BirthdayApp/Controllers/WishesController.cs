using BirthdayApp.DTO;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using System.Net.Mime;
using System.Security.Claims;

namespace BirthdayApp.Controllers
{
    [ApiController]
    [Route("api/wishes")]
    [Authorize]
    // Every error below names its type; the framework's 401 has no body.
    [ProducesErrorResponseType(typeof(void))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public class WishesController : ControllerBase
    {
        private readonly IWishItemService _services;
        public WishesController(IWishItemService services)
        {
            _services = services;
        }

        [HttpGet]
        [ProducesResponseType(typeof(IEnumerable<MyWishDTO>), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        public async Task<IActionResult> GetMyList()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null)
            {
                return Unauthorized();
            }
            var wishes = await _services.GetMyWishListAsync(userId);
            return Ok(wishes);
        }

        [HttpPost]
        [Consumes(MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(MyWishDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> AddWish(AddWishItemDTO addWishItemDTO)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var wishes = await _services.AddAsync(userId!, addWishItemDTO);

            return Ok(wishes);
        }

        [HttpGet("{id}")]
        [ProducesResponseType(typeof(MyWishDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> GetWishById(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null)
            {
                return Unauthorized();
            }
            var ItemList = await _services.GetByIdAsync(id, userId);
            return Ok(ItemList);
        }

        [HttpGet("/api/friends/{friendId}/wishes")]
        [ProducesResponseType(typeof(IEnumerable<FriendWishDTO>), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> GetFriendWishes(string friendId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null)
            {
                return Unauthorized();
            }
            var ItemList = await _services.GetFriendWishesAsync(friendId, userId);
            return Ok(ItemList);
        }

        [HttpDelete("{id}")]
        [ProducesResponseType(typeof(MyWishDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> DeleteWish(int id)
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            if (userId == null)
            {
                return Unauthorized();
            }
            var delete = await _services.DeleteAsync(id, userId);
            return Ok(delete);
        }

        [HttpPut("{id}")]
        [Consumes(MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(MyWishDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> UpdateWish(int id, UpdateWishItemDTO dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier); 
            if (userId == null)
            {
                return Unauthorized();
            }
            var update = await _services.UpdateAsync(id, userId, dto);
            return Ok(update);
        }

        [HttpPost("{id}/booking")]
        [ProducesResponseType(typeof(FriendWishDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> BookWish(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null)
            {
                return Unauthorized();
            }
            var book = await _services.BookWishAsync(id, userId);
            return Ok(book);
        }

        [HttpDelete("{id}/booking")]
        [ProducesResponseType(typeof(FriendWishDTO), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
        public async Task<IActionResult> UnbookWish(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null)
            {
                return Unauthorized();
            }
            var unbook = await _services.UnBookWishAsync(id, userId);
            return Ok(unbook);
        }
    }
}
