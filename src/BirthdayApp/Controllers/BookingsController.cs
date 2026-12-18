using BirthdayApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace BirthdayApp.Controllers
{
    /// <summary>
    /// The gifts the current user booked. Booking and unbooking a wish stay on /api/wishes/{id}/booking.
    /// </summary>
    [ApiController]
    [Route("api/bookings")]
    [Authorize]
    public class BookingsController : ControllerBase
    {
        private readonly IWishItemService _services;

        public BookingsController(IWishItemService services)
        {
            _services = services;
        }

        [HttpGet]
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
