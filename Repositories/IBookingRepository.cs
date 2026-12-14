using hotel_booking_services.Models;

namespace hotel_booking_services.Repositories;

public interface IBookingRepository
{
    Task<CreateBookingResponse> CreateBookingAsync(CreateBookingRequest request, string idempotencyKey, CancellationToken cancellationToken);
    Task<BookingResponse?> GetBookingAsync(string bookingId, CancellationToken cancellationToken);
    Task<CancelBookingResponse> CancelBookingAsync(string bookingId, string? reason, CancellationToken cancellationToken);
}