using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace SIPriceUpdateOutFunction;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<ReceiverOptions>()
            .Bind(configuration.GetSection(ReceiverOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var serviceBusConnection = configuration["ServiceBusConnection"];
        if (string.IsNullOrWhiteSpace(serviceBusConnection))
        {
            throw new InvalidOperationException("ServiceBusConnection setting is required.");
        }

        services.AddSingleton(_ => new ServiceBusClient(serviceBusConnection));
        services.AddSingleton<IMessageQueueClient, MessageQueueClient>();

        services.AddHttpClient<IStoresClient, StoresClient>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<ReceiverOptions>>().Value;
            client.BaseAddress = new Uri(options.Url);
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });

        services.AddScoped<IInboundService, InboundService>();
        services.AddScoped<IPriceUpdateService, PriceUpdateService>();
        services.AddScoped<IInOrderDelivery, PriceUpdateService>();
        services.AddScoped<InOrderQueueProcessor>();

        return services;
    }
}
