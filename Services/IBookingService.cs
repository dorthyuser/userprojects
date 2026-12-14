using hotel_booking_services.Models;

namespace hotel_booking_services.Services;

public interface IBookingService
{
    Task<CreateBookingResponse> CreateBookingAsync(CreateBookingRequest request, string idempotencyKey, CancellationToken cancellationToken);
    Task<BookingResponse?> GetBookingAsync(string bookingId, CancellationToken cancellationToken);
    Task<CancelBookingResponse?> CancelBookingAsync(string bookingId, CancelBookingRequest request, CancellationToken cancellationToken);
}