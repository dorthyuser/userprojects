using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerLookupFromS4HANAFunction;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<S4HanaOptions>()
            .Bind(configuration.GetSection(S4HanaOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services
            .AddOptions<S4HanaCredentialOptions>()
            .Bind(configuration.GetSection(S4HanaCredentialOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<OAuth2TokenClient>();
        services.AddHttpClient<ODataV2Receiver>();
        services.AddScoped<ICustomerLookupFromS4HANAService, CustomerLookupFromS4HANAService>();

        return services;
    }
}
