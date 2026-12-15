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

        var serviceBusConnection = configuration["ServiceBusConnection"];
        if (string.IsNullOrWhiteSpace(serviceBusConnection))
        {
            throw new InvalidOperationException("Configuration value ServiceBusConnection is required.");
        }

        services.AddSingleton(_ => new ServiceBusClient(serviceBusConnection));
        services.AddSingleton(sp => sp.GetRequiredService<ServiceBusClient>().CreateSender("pipo-si_priceupdate_out"));
        services.AddSingleton<IMessageQueueClient, MessageQueueClient>();

        services.AddHttpClient<IStoresClient, StoresClient>((sp, client) =>
        {
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<StoresReceiverOptions>>().Value;
            client.BaseAddress = new Uri(options.Url);
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            var credentials = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{options.User}:{options.Password}"));
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", credentials);
        });

        services.AddScoped<IInboundService, InboundService>();
        services.AddScoped<IPriceUpdateService, PriceUpdateService>();
        services.AddScoped<IInOrderDelivery, PriceUpdateService>();
        services.AddScoped<InOrderQueueProcessor>();

        return services;
    }
}
