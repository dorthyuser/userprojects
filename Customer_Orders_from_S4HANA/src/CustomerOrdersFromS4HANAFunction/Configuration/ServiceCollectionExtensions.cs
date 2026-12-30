using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerOrdersFromS4HANAFunction;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<FlowParametersOptions>()
            .Bind(configuration.GetSection(FlowParametersOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services
            .AddOptions<S4HanaCredentialOptions>()
            .Bind(configuration.GetSection(S4HanaCredentialOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<ODataV2Receiver>();
        services.AddHttpClient<OAuth2TokenClient>();
        services.AddScoped<ICustomerOrdersFromS4HANAService, CustomerOrdersFromS4HANAService>();

        return services;
    }
}
