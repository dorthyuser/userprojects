using hotel_booking_services.Models;

namespace hotel_booking_services.Repositories;

public interface IHotelRepository
{
    Task<HotelSearchResponse> SearchHotelsAsync(HotelSearchRequest request, CancellationToken cancellationToken);
}