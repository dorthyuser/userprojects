using System.Globalization;
using hotel_booking_services.Models;
using hotel_booking_services.Repositories;

namespace hotel_booking_services.Services;

public sealed class HotelService : IHotelService
{
    private readonly IHotelRepository _hotelRepository;
    private readonly ILogger<HotelService> _logger;

    public HotelService(IHotelRepository hotelRepository, ILogger<HotelService> logger)
    {
        _hotelRepository = hotelRepository;
        _logger = logger;
    }

    public async Task<HotelSearchResponse> SearchHotelsAsync(HotelSearchRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Validating request...");
        ValidateRequest(request);
        _logger.LogInformation("Validation passed.");
        return await _hotelRepository.SearchHotelsAsync(request, cancellationToken);
    }

    private static void ValidateRequest(HotelSearchRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.City) || request.City.Length > 100) throw new ArgumentException("city invalid");
        if (!DateOnly.TryParseExact(request.CheckInDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var checkIn)) throw new ArgumentException("checkInDate invalid");
        if (!DateOnly.TryParseExact(request.CheckOutDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var checkOut)) throw new ArgumentException("checkOutDate invalid");
        if (checkOut <= checkIn) throw new ArgumentException("checkOutDate invalid");
        if (request.Guests < 1) throw new ArgumentException("guests invalid");
        if (request.Page is not null && request.Page < 1) throw new ArgumentException("page invalid");
        if (request.PageSize is not null && (request.PageSize < 1 || request.PageSize > 100)) throw new ArgumentException("pageSize invalid");
    }
}