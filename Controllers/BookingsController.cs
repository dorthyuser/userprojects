using hotel_booking_services.Models;
using hotel_booking_services.Services;
using Microsoft.AspNetCore.Mvc;

namespace hotel_booking_services.Controllers;

[ApiController]
public sealed class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;
    private readonly ILogger<BookingsController> _logger;

    public BookingsController(IBookingService bookingService, ILogger<BookingsController> logger)
    {
        _bookingService = bookingService;
        _logger = logger;
    }

    [HttpGet("/bookings/{bookingId}")]
    public async Task<ActionResult<BookingResponse>> GetBooking([FromRoute] string bookingId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP GET /bookings/{BookingId} received.", bookingId);
        var result = await _bookingService.GetBookingAsync(bookingId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("/bookings")]
    public async Task<ActionResult<CreateBookingResponse>> CreateBooking([FromHeader(Name = "Idempotency-Key")] string idempotencyKey, [FromBody] CreateBookingRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP POST /bookings received.");
        var result = await _bookingService.CreateBookingAsync(request, idempotencyKey, cancellationToken);
        return Created($"/bookings/{result.BookingId}", result);
    }

    [HttpPost("/bookings/{bookingId}/cancel")]
    public async Task<ActionResult<CancelBookingResponse>> CancelBooking([FromRoute] string bookingId, [FromBody] CancelBookingRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP POST /bookings/{BookingId}/cancel received.", bookingId);
        var result = await _bookingService.CancelBookingAsync(bookingId, request, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}