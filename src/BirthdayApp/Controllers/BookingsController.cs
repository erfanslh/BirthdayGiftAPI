using BirthdayApp.DTO;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;
using System.Security.Claims;

namespace BirthdayApp.Controllers
{
    /// <summary>
    /// The gifts the current user booked. Booking and unbooking a wish stay on /api/wishes/{id}/booking.
    /// </summary>
    [ApiController]
    [Route("api/bookings")]
    [Authorize]
    // The framework's 401 has no body.
    [ProducesErrorResponseType(typeof(void))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public class BookingsController : ControllerBase
    {
        private readonly IWishItemService _services;

        public BookingsController(IWishItemService services)
        {
            _services = services;
        }

        [HttpGet]
        [ProducesResponseType(typeof(IEnumerable<MyBookingDTO>), StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        public async Task<IActionResult> GetMyBookings()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null)
            {
                return Unauthorized();
            }
            var bookings = await _services.GetMyBookingsAsync(userId);
            return Ok(bookings);
        }
    }
}
