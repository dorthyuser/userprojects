using System.Globalization;
using hotel_booking_services.Models;
using hotel_booking_services.Repositories;

namespace hotel_booking_services.Services;

public sealed class BookingService : IBookingService
{
    private readonly IBookingRepository _bookingRepository;
    private readonly ILogger<BookingService> _logger;

    public BookingService(IBookingRepository bookingRepository, ILogger<BookingService> logger)
    {
        _bookingRepository = bookingRepository;
        _logger = logger;
    }

    public async Task<CreateBookingResponse> CreateBookingAsync(CreateBookingRequest request, string idempotencyKey, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Validating request...");
        ValidateCreateRequest(request, idempotencyKey);
        _logger.LogInformation("Validation passed.");
        var result = await _bookingRepository.CreateBookingAsync(request, idempotencyKey, cancellationToken);
        _logger.LogInformation("Response sent. BookingId={BookingId}", result.BookingId);
        return result;
    }

    public async Task<BookingResponse?> GetBookingAsync(string bookingId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Validating request...");
        if (string.IsNullOrWhiteSpace(bookingId) || bookingId.Length > 32)
        {
            _logger.LogWarning("Validation failed for bookingId: invalid length.");
            return null;
        }
        _logger.LogInformation("Validation passed.");
        return await _bookingRepository.GetBookingAsync(bookingId, cancellationToken);
    }

    public async Task<CancelBookingResponse?> CancelBookingAsync(string bookingId, CancelBookingRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Validating request...");
        if (string.IsNullOrWhiteSpace(bookingId) || bookingId.Length > 32)
        {
            _logger.LogWarning("Validation failed for bookingId: invalid length.");
            return null;
        }
        if (request.Reason is not null && request.Reason.Length > 500)
        {
            _logger.LogWarning("Validation failed for reason: max length 500.");
            return null;
        }
        _logger.LogInformation("Validation passed.");
        var result = await _bookingRepository.CancelBookingAsync(bookingId, request.Reason, cancellationToken);
        _logger.LogInformation("Response sent. BookingId={BookingId}", result.BookingId);
        return result;
    }

    private static void ValidateCreateRequest(CreateBookingRequest request, string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(request.HotelId) || request.HotelId.Length > 32) throw new ArgumentException("hotelId invalid");
        if (string.IsNullOrWhiteSpace(request.GuestName) || request.GuestName.Length > 120) throw new ArgumentException("guestName invalid");
        if (string.IsNullOrWhiteSpace(request.GuestEmail) || request.GuestEmail.Length > 254) throw new ArgumentException("guestEmail invalid");
        if (request.GuestPhone is not null && request.GuestPhone.Length > 20) throw new ArgumentException("guestPhone invalid");
        if (string.IsNullOrWhiteSpace(request.CheckInDate) || string.IsNullOrWhiteSpace(request.CheckOutDate)) throw new ArgumentException("dates invalid");
        if (string.IsNullOrWhiteSpace(request.RoomType) || request.RoomType.Length > 50) throw new ArgumentException("roomType invalid");
        if (request.Rooms < 1) throw new ArgumentException("rooms invalid");
        if (request.Guests < 1) throw new ArgumentException("guests invalid");
        if (request.SpecialRequests is not null && request.SpecialRequests.Length > 1000) throw new ArgumentException("specialRequests invalid");
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 64) throw new ArgumentException("idempotencyKey invalid");
        if (!DateOnly.TryParseExact(request.CheckInDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var checkIn)) throw new ArgumentException("checkInDate invalid");
        if (!DateOnly.TryParseExact(request.CheckOutDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var checkOut)) throw new ArgumentException("checkOutDate invalid");
        if (checkOut <= checkIn) throw new ArgumentException("checkOutDate invalid");
    }
}