using System.ComponentModel.DataAnnotations;

namespace hotel_booking_services.Models;

public sealed class CreateBookingRequest
{
    [Required]
    [MaxLength(32)]
    public string HotelId { get; set; } = string.Empty;

    [Required]
    [MinLength(1)]
    [MaxLength(120)]
    public string GuestName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(254)]
    public string GuestEmail { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? GuestPhone { get; set; }

    [Required]
    public string CheckInDate { get; set; } = string.Empty;

    [Required]
    public string CheckOutDate { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string RoomType { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int Rooms { get; set; }

    [Range(1, int.MaxValue)]
    public int Guests { get; set; }

    [MaxLength(1000)]
    public string? SpecialRequests { get; set; }

    [Required]
    [MaxLength(64)]
    public string IdempotencyKey { get; set; } = string.Empty;
}

public sealed class CancelBookingRequest
{
    [MaxLength(500)]
    public string? Reason { get; set; }
}

public sealed class HotelSearchRequest
{
    [Required]
    [MinLength(1)]
    [MaxLength(100)]
    public string City { get; set; } = string.Empty;

    [Required]
    public string CheckInDate { get; set; } = string.Empty;

    [Required]
    public string CheckOutDate { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int Guests { get; set; }

    [Range(1, int.MaxValue)]
    public int? Page { get; set; }

    [Range(1, 100)]
    public int? PageSize { get; set; }
}