using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ReceiveIRTMasterDataFromIRTDuringAClinicalStudyFunction;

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
            .AddOptions<ODataReceiverOAuthOptions>()
            .Bind(configuration.GetSection(ODataReceiverOAuthOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<ODataV4Receiver>();
        services.AddHttpClient<OAuth2TokenClient>();
        services.AddCpiDataStore(configuration);

        services.AddScoped<IReceiveIrtMasterDataService, ReceiveIrtMasterDataService>();

        return services;
    }
}
