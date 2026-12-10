using System;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SIPriceUpdateOutFunction;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<StoresReceiverOptions>()
            .Bind(configuration.GetSection(StoresReceiverOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<IStoresClient, StoresClient>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<StoresReceiverOptions>>().Value;
            client.BaseAddress = new Uri(options.Url);
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });

        var serviceBusConnection = configuration["ServiceBusConnection"];
        if (string.IsNullOrWhiteSpace(serviceBusConnection))
        {
            throw new InvalidOperationException("Configuration value 'ServiceBusConnection' is required.");
        }

        services.AddSingleton(_ => new ServiceBusClient(serviceBusConnection));
        services.AddSingleton(serviceProvider =>
        {
            var serviceBusClient = serviceProvider.GetRequiredService<ServiceBusClient>();
            return serviceBusClient.CreateSender("pipo-si_priceupdate_out");
        });
        services.AddSingleton<IMessageQueueClient, MessageQueueClient>();

        services.AddScoped<IInboundService, InboundService>();
        services.AddScoped<IPriceUpdateService, PriceUpdateService>();
        services.AddScoped<IInOrderDelivery, PriceUpdateService>();
        services.AddScoped<InOrderQueueProcessor>();

        return services;
    }
}
