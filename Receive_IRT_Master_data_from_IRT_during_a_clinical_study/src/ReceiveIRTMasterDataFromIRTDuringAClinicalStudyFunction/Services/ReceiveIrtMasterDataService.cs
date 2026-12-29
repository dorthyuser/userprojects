using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ReceiveIRTMasterDataFromIRTDuringAClinicalStudyFunction;

public sealed class ReceiveIrtMasterDataService(
    IOptions<FlowParametersOptions> flowParametersOptions,
    IOptions<ODataReceiverOAuthOptions> oDataReceiverOAuthOptions,
    ODataV4Receiver oDataV4Receiver,
    DataStore dataStore,
    ILogger<ReceiveIrtMasterDataService> logger) : IReceiveIrtMasterDataService
{
    private readonly FlowParametersOptions _flowParameters = flowParametersOptions.Value;
    private readonly ODataReceiverOAuthOptions _oAuthOptions = oDataReceiverOAuthOptions.Value;

    public async Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken)
    {
        try
        {
            exchange.Body = JsonToXmlConverter.Convert(exchange.Body, "root", null, null, ":");

            exchange.Headers["identifier"] = CpiXPath.Evaluate(exchange.Body, "/root/identifier", CpiXPath.NamespaceMapping(""));
            exchange.Headers["type"] = CpiXPath.Evaluate(exchange.Body, "/root/type", CpiXPath.NamespaceMapping(""));
            exchange.Headers["protocolID"] = CpiXPath.Evaluate(exchange.Body, "/root/protocolID", CpiXPath.NamespaceMapping(""));
            exchange.Headers["IRTIdentifier"] = CpiXPath.Evaluate(exchange.Body, "/root/IRTIdentifier", CpiXPath.NamespaceMapping(""));

            XsltMapping.Apply("XSLTMapping1.xsl", exchange, XsltOutput.Bytes);

            Script1Script.ProcessData(exchange);

            await oDataV4Receiver.CallAsync(
                new ODataReceiverSettings(
                    ServiceAddress: _flowParameters.ODataEndpoint,
                    Operation: "update",
                    ResourcePath: CpiSimple.Evaluate("${property.resourcePath}", exchange),
                    Query: null,
                    Authentication: "OAuth2ClientCredentials",
                    User: null,
                    Password: null,
                    OAuth2: new OAuth2ClientCredential(
                        _oAuthOptions.TokenUrl,
                        _oAuthOptions.ClientId,
                        _oAuthOptions.ClientSecret,
                        _oAuthOptions.Scope,
                        _oAuthOptions.CredentialsInHeader),
                    CsrfProtected: false,
                    TimeoutMinutes: 1,
                    RequestHeaders: "*",
                    ResponseHeaders: "*"),
                exchange,
                cancellationToken);

            await dataStore.WriteAsync(
                new DataStoreWrite(
                    StoreName: _flowParameters.DataStoreName,
                    Visibility: "local",
                    EntryId: null,
                    ExpirationDays: 30,
                    AlertDays: 2,
                    Encrypt: true,
                    Overwrite: false,
                    IncludeHeaders: false),
                exchange,
                "Receive_IRT_Master_data_from_IRT_during_a_clinical_study",
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Integration flow failed and will escalate.");
            exchange.Properties["CamelExceptionCaught"] = exception;
            throw new FlowEscalationException("The integration flow escalated.", exception);
        }
    }
}
