using hotel_booking_services.Models;

namespace hotel_booking_services.Services;

public interface IHotelService
{
    Task<HotelSearchResponse> SearchHotelsAsync(HotelSearchRequest request, CancellationToken cancellationToken);
}