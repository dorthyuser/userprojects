using hotel_booking_services.Models;
using Npgsql;

namespace hotel_booking_services.Repositories;

public sealed class HotelRepository : IHotelRepository
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<HotelRepository> _logger;

    public HotelRepository(NpgsqlDataSource dataSource, ILogger<HotelRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task<HotelSearchResponse> SearchHotelsAsync(HotelSearchRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("DB operation start: SELECT on hotels.");
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(@"SELECT h.hotel_id, h.hotel_name, h.city, COALESCE(i.available_rooms, 0), COALESCE(i.nightly_rate, 0), COALESCE(i.currency, 'USD') FROM hotels h LEFT JOIN hotel_room_inventory i ON i.hotel_id = h.hotel_id WHERE h.city = @city AND h.is_active = TRUE ORDER BY h.hotel_name ASC", connection);
        command.Parameters.AddWithValue("city", request.City.Trim());
        var items = new List<HotelSearchItemResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new HotelSearchItemResponse { HotelId = reader.GetString(0), HotelName = reader.GetString(1), City = reader.GetString(2), AvailableRooms = reader.GetInt32(3), MinNightlyRate = reader.GetDecimal(4), Currency = reader.GetString(5) });
        }
        var page = request.Page ?? 1;
        var pageSize = request.PageSize ?? 20;
        var totalItems = items.Count;
        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
        return new HotelSearchResponse { Data = items.Skip((page - 1) * pageSize).Take(pageSize).ToList(), Page = page, PageSize = pageSize, TotalItems = totalItems, TotalPages = totalPages };
    }
}