using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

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
            .AddOptions<ODataReceiverOAuth2Options>()
            .Bind(configuration.GetSection(ODataReceiverOAuth2Options.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<ODataV4Receiver>();
        services.AddHttpClient<OAuth2TokenClient>();
        services.AddCpiDataStore(configuration);

        services.AddScoped<IReceiveIrtActualsDataFromIrtDuringAClinicalStudyService, ReceiveIrtActualsDataFromIrtDuringAClinicalStudyService>();

        return services;
    }
}
