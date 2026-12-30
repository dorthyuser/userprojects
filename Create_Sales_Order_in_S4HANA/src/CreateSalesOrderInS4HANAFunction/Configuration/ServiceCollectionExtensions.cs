using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CreateSalesOrderInS4HANAFunction;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<SalesOrderFlowOptions>()
            .Bind(configuration.GetSection(SalesOrderFlowOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services
            .AddOptions<S4HanaCredentialOptions>()
            .Bind(configuration.GetSection(S4HanaCredentialOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<OAuth2TokenClient>();
        services.AddHttpClient<ODataV2Receiver>();
        services.AddScoped<ICreateSalesOrderInS4HANAService, CreateSalesOrderInS4HANAService>();

        return services;
    }
}