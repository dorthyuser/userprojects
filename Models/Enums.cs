using System.Text.Json.Serialization;

namespace hotel_booking_services.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BookingStatusEnum
{
    PENDING,
    CONFIRMED,
    CANCELLED
}