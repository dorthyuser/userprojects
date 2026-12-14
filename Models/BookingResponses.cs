using System.Text.Json.Serialization;

namespace hotel_booking_services.Models;

public sealed class BookingResponse
{
    [JsonPropertyName("bookingId")]
    public string BookingId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("hotelId")]
    public string HotelId { get; set; } = string.Empty;

    [JsonPropertyName("hotelName")]
    public string? HotelName { get; set; }

    [JsonPropertyName("guestName")]
    public string GuestName { get; set; } = string.Empty;

    [JsonPropertyName("guestEmail")]
    public string GuestEmail { get; set; } = string.Empty;

    [JsonPropertyName("guestPhone")]
    public string? GuestPhone { get; set; }

    [JsonPropertyName("checkInDate")]
    public string CheckInDate { get; set; } = string.Empty;

    [JsonPropertyName("checkOutDate")]
    public string CheckOutDate { get; set; } = string.Empty;

    [JsonPropertyName("roomType")]
    public string RoomType { get; set; } = string.Empty;

    [JsonPropertyName("rooms")]
    public int Rooms { get; set; }

    [JsonPropertyName("guests")]
    public int Guests { get; set; }

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; set; }

    [JsonPropertyName("currency")]
    public string Currency { get; set; } = string.Empty;

    [JsonPropertyName("specialRequests")]
    public string? SpecialRequests { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTimeOffset CreatedAt { get; set; }

    [JsonPropertyName("updatedAt")]
    public DateTimeOffset UpdatedAt { get; set; }

    [JsonPropertyName("cancelledAt")]
    public DateTimeOffset? CancelledAt { get; set; }
}

public sealed class CreateBookingResponse
{
    [JsonPropertyName("bookingId")]
    public string BookingId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("hotelId")]
    public string HotelId { get; set; } = string.Empty;

    [JsonPropertyName("guestName")]
    public string GuestName { get; set; } = string.Empty;

    [JsonPropertyName("guestEmail")]
    public string GuestEmail { get; set; } = string.Empty;

    [JsonPropertyName("checkInDate")]
    public string CheckInDate { get; set; } = string.Empty;

    [JsonPropertyName("checkOutDate")]
    public string CheckOutDate { get; set; } = string.Empty;

    [JsonPropertyName("roomType")]
    public string RoomType { get; set; } = string.Empty;

    [JsonPropertyName("rooms")]
    public int Rooms { get; set; }

    [JsonPropertyName("guests")]
    public int Guests { get; set; }

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; set; }

    [JsonPropertyName("currency")]
    public string Currency { get; set; } = string.Empty;

    [JsonPropertyName("createdAt")]
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class CancelBookingResponse
{
    [JsonPropertyName("bookingId")]
    public string BookingId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("cancelledAt")]
    public DateTimeOffset CancelledAt { get; set; }
}

public sealed class HotelSearchResponse
{
    [JsonPropertyName("data")]
    public List<HotelSearchItemResponse> Data { get; set; } = new();

    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("pageSize")]
    public int PageSize { get; set; }

    [JsonPropertyName("totalItems")]
    public int TotalItems { get; set; }

    [JsonPropertyName("totalPages")]
    public int TotalPages { get; set; }
}

public sealed class HotelSearchItemResponse
{
    [JsonPropertyName("hotelId")]
    public string HotelId { get; set; } = string.Empty;

    [JsonPropertyName("hotelName")]
    public string HotelName { get; set; } = string.Empty;

    [JsonPropertyName("city")]
    public string City { get; set; } = string.Empty;

    [JsonPropertyName("availableRooms")]
    public int AvailableRooms { get; set; }

    [JsonPropertyName("minNightlyRate")]
    public decimal MinNightlyRate { get; set; }

    [JsonPropertyName("currency")]
    public string Currency { get; set; } = string.Empty;
}