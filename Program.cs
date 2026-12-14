using System.Text.Json.Serialization;
using hotel_booking_services.Infrastructure;
using hotel_booking_services.Repositories;
using hotel_booking_services.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddControllers();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IBookingRepository, BookingRepository>();
builder.Services.AddScoped<IHotelService, HotelService>();
builder.Services.AddScoped<IHotelRepository, HotelRepository>();

var host = SecretsHelper.Get("host", "POSTGRESQL_HOST");
var portValue = SecretsHelper.Get("port", "POSTGRESQL_PORT");
var database = SecretsHelper.Get("dbname", "POSTGRESQL_DATABASE");
var username = SecretsHelper.Get("username", "POSTGRESQL_USERNAME");
var password = SecretsHelper.Get("password", "POSTGRESQL_PASSWORD");
var port = int.TryParse(portValue, out var parsedPort) ? parsedPort : 5432;

var dataSourceBuilder = new NpgsqlDataSourceBuilder($"Host={host};Port={port};Database={database};Username={username};Password={password};Ssl Mode=require;Trust Server Certificate=false");
var dataSource = dataSourceBuilder.Build();
builder.Services.AddSingleton(dataSource);

var app = builder.Build();
app.MapControllers();
app.Run();