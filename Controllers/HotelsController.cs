using hotel_booking_services.Models;
using hotel_booking_services.Services;
using Microsoft.AspNetCore.Mvc;

namespace hotel_booking_services.Controllers;

[ApiController]
public sealed class HotelsController : ControllerBase
{
    private readonly IHotelService _hotelService;
    private readonly ILogger<HotelsController> _logger;

    public HotelsController(IHotelService hotelService, ILogger<HotelsController> logger)
    {
        _hotelService = hotelService;
        _logger = logger;
    }

    [HttpGet("/hotels")]
    public async Task<ActionResult<HotelSearchResponse>> SearchHotels([FromQuery] HotelSearchRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP GET /hotels received.");
        var result = await _hotelService.SearchHotelsAsync(request, cancellationToken);
        return Ok(result);
    }
}