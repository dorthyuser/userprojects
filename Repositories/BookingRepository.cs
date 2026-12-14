using hotel_booking_services.Models;
using Npgsql;

namespace hotel_booking_services.Repositories;

public sealed class BookingRepository : IBookingRepository
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<BookingRepository> _logger;

    public BookingRepository(NpgsqlDataSource dataSource, ILogger<BookingRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task<CreateBookingResponse> CreateBookingAsync(CreateBookingRequest request, string idempotencyKey, CancellationToken cancellationToken)
    {
        _logger.LogInformation("DB operation start: INSERT on bookings.");
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var bookingId = $"b_{Guid.NewGuid():N}"[..32];
            var now = DateTimeOffset.UtcNow;
            await using var command = new NpgsqlCommand(@"INSERT INTO bookings (booking_id, hotel_id, room_type, guest_name, guest_email, guest_phone, check_in_date, check_out_date, rooms, guests, total_amount, currency, status, special_requests, created_at, updated_at)
VALUES (@booking_id, @hotel_id, @room_type, @guest_name, @guest_email, @guest_phone, @check_in_date, @check_out_date, @rooms, @guests, @total_amount, @currency, @status, @special_requests, @created_at, @updated_at)", connection, transaction);
            command.Parameters.AddWithValue("booking_id", bookingId);
            command.Parameters.AddWithValue("hotel_id", request.HotelId);
            command.Parameters.AddWithValue("room_type", request.RoomType);
            command.Parameters.AddWithValue("guest_name", request.GuestName.Trim());
            command.Parameters.AddWithValue("guest_email", request.GuestEmail.Trim().ToLowerInvariant());
            command.Parameters.AddWithValue("guest_phone", (object?)request.GuestPhone?.Trim() ?? DBNull.Value);
            command.Parameters.AddWithValue("check_in_date", DateOnly.Parse(request.CheckInDate));
            command.Parameters.AddWithValue("check_out_date", DateOnly.Parse(request.CheckOutDate));
            command.Parameters.AddWithValue("rooms", request.Rooms);
            command.Parameters.AddWithValue("guests", request.Guests);
            command.Parameters.AddWithValue("total_amount", 0m);
            command.Parameters.AddWithValue("currency", "USD");
            command.Parameters.AddWithValue("status", BookingStatusEnum.CONFIRMED.ToString());
            command.Parameters.AddWithValue("special_requests", (object?)request.SpecialRequests?.Trim() ?? DBNull.Value);
            command.Parameters.AddWithValue("created_at", now);
            command.Parameters.AddWithValue("updated_at", now);
            await command.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation("DB success: bookings identifier {BookingId}.", bookingId);
            return new CreateBookingResponse { BookingId = bookingId, Status = BookingStatusEnum.CONFIRMED.ToString(), HotelId = request.HotelId, GuestName = request.GuestName.Trim(), GuestEmail = request.GuestEmail.Trim().ToLowerInvariant(), CheckInDate = request.CheckInDate, CheckOutDate = request.CheckOutDate, RoomType = request.RoomType, Rooms = request.Rooms, Guests = request.Guests, TotalAmount = 0m, Currency = "USD", CreatedAt = now };
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "DB error on bookings INSERT.");
            throw;
        }
    }

    public async Task<BookingResponse?> GetBookingAsync(string bookingId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("DB operation start: SELECT on bookings.");
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(@"SELECT booking_id, status, hotel_id, '' AS hotel_name, guest_name, guest_email, guest_phone, check_in_date, check_out_date, room_type, rooms, guests, total_amount, currency, special_requests, created_at, updated_at, cancelled_at FROM bookings WHERE booking_id = @booking_id", connection);
        command.Parameters.AddWithValue("booking_id", bookingId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return null;
        return new BookingResponse { BookingId = reader.GetString(0), Status = reader.GetString(1), HotelId = reader.GetString(2), HotelName = reader.GetString(3), GuestName = reader.GetString(4), GuestEmail = reader.GetString(5), GuestPhone = reader.IsDBNull(6) ? null : reader.GetString(6), CheckInDate = reader.GetDateOnly(7).ToString("yyyy-MM-dd"), CheckOutDate = reader.GetDateOnly(8).ToString("yyyy-MM-dd"), RoomType = reader.GetString(9), Rooms = reader.GetInt32(10), Guests = reader.GetInt32(11), TotalAmount = reader.GetDecimal(12), Currency = reader.GetString(13), SpecialRequests = reader.IsDBNull(14) ? null : reader.GetString(14), CreatedAt = reader.GetFieldValue<DateTimeOffset>(15), UpdatedAt = reader.GetFieldValue<DateTimeOffset>(16), CancelledAt = reader.IsDBNull(17) ? null : reader.GetFieldValue<DateTimeOffset>(17) };
    }

    public async Task<CancelBookingResponse> CancelBookingAsync(string bookingId, string? reason, CancellationToken cancellationToken)
    {
        _logger.LogInformation("DB operation start: UPDATE on bookings.");
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var now = DateTimeOffset.UtcNow;
            await using var command = new NpgsqlCommand(@"UPDATE bookings SET status = @status, cancelled_at = @cancelled_at, cancel_reason = @cancel_reason, updated_at = @updated_at WHERE booking_id = @booking_id", connection, transaction);
            command.Parameters.AddWithValue("status", BookingStatusEnum.CANCELLED.ToString());
            command.Parameters.AddWithValue("cancelled_at", now);
            command.Parameters.AddWithValue("cancel_reason", (object?)reason?.Trim() ?? DBNull.Value);
            command.Parameters.AddWithValue("updated_at", now);
            command.Parameters.AddWithValue("booking_id", bookingId);
            await command.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation("DB success: bookings identifier {BookingId}.", bookingId);
            return new CancelBookingResponse { BookingId = bookingId, Status = BookingStatusEnum.CANCELLED.ToString(), CancelledAt = now };
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "DB error on bookings UPDATE.");
            throw;
        }
    }
}