using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FetchStudyInformationDataFromClinicalStudyAPIFunction;

public sealed class FetchStudyInformationDataFromClinicalStudyApiService(
    ODataV4Receiver oDataV4Receiver,
    DataStore dataStore,
    ILogger<FetchStudyInformationDataFromClinicalStudyApiService> logger,
    IOptions<FlowParametersOptions> flowParametersOptions,
    IOptions<ClinicalStudyApiOAuthOptions> clinicalStudyApiOAuthOptions) : IFetchStudyInformationDataFromClinicalStudyApiService
{
    private const string FlowKey = "Fetch_study_information_data_from_Clinical_study_API";

    public async Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken)
    {
        try
        {
            await oDataV4Receiver.CallAsync(
                new ODataReceiverSettings(
                    ServiceAddress: flowParametersOptions.Value.ODataEndpoint,
                    Operation: "get",
                    ResourcePath: CpiSimple.Evaluate(flowParametersOptions.Value.ApiResourcePath, exchange) ?? string.Empty,
                    Query: null,
                    Authentication: "OAuth2ClientCredentials",
                    User: null,
                    Password: null,
                    OAuth2: new OAuth2ClientCredential(
                        clinicalStudyApiOAuthOptions.Value.TokenUrl,
                        clinicalStudyApiOAuthOptions.Value.ClientId,
                        clinicalStudyApiOAuthOptions.Value.ClientSecret,
                        clinicalStudyApiOAuthOptions.Value.Scope,
                        clinicalStudyApiOAuthOptions.Value.CredentialsInHeader),
                    CsrfProtected: false,
                    TimeoutMinutes: 1,
                    RequestHeaders: "*",
                    ResponseHeaders: ""),
                exchange,
                cancellationToken);

            await dataStore.WriteAsync(
                new DataStoreWrite(
                    StoreName: flowParametersOptions.Value.DatastoreName,
                    Visibility: "local",
                    EntryId: null,
                    ExpirationDays: 30,
                    AlertDays: 2,
                    Encrypt: true,
                    Overwrite: false,
                    IncludeHeaders: false),
                exchange,
                FlowKey,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            exchange.Properties["CamelExceptionCaught"] = exception;
            logger.LogError(exception, "Flow {FlowKey} handled an exception in the exception subprocess", FlowKey);
        }
    }
}
